// The /music lookups of Libreglot.Api (see MusicLookup.cs) as Cloudflare Pages Functions, so the web app finds songs
// without a server of its own: the browser can't call LRCLIB, YouTube or Spotify itself (CORS).

const userAgent = 'Libreglot/1.0 (open-source language learning app)';
const timeout = 28_000;
export const day = 24 * 60 * 60;

/** The lyrics service couldn't be reached (offline) or was slow or failing. */
export class MusicUnavailable extends Error {
    constructor(offline) {
        super(offline ? "The lyrics service can't be reached." : 'The lyrics service took too long or failed to answer.');
        this.offline = offline;
    }
}

export const isId = id => typeof id === 'string' && /^[A-Za-z0-9_-]{1,32}$/.test(id);

export const query = request => new URL(request.url).searchParams;

export function json(value, status = 200, maxAge = 0) {
    return new Response(JSON.stringify(value), {
        status,
        headers: {
            'Content-Type': 'application/json; charset=utf-8',
            'Cache-Control': maxAge > 0 ? `public, max-age=${maxAge}` : 'no-store'
        }
    });
}

/**
 * Answers from Cloudflare's cache when it can, otherwise with <c>produce</c> (a JSON value, or a Response for errors).
 * Only found things are kept, so a moment of failure (or YouTube showing an empty page) isn't remembered.
 */
export async function cached(context, maxAge, produce) {
    const cache = globalThis.caches?.default;
    const key = new Request(new URL(context.request.url).toString(), { method: 'GET' });
    if (cache) {
        try {
            const hit = await cache.match(key);
            if (hit) return hit;
        } catch { /* no cache here: just look it up */ }
    }
    const value = await produce();
    if (value instanceof Response) return value;
    const found = value !== null && value !== undefined && !(Array.isArray(value) && value.length === 0);
    const response = json(value, 200, found ? maxAge : 0);
    if (found && cache) context.waitUntil(cache.put(key, response.clone()).catch(() => { }));
    return response;
}

const headers = extra => ({ 'User-Agent': userAgent, 'Accept-Language': 'en', ...extra });

// Saying no to YouTube's cookie consent page (shown to European visitors instead of the results).
const youTubeHeaders = { Cookie: 'SOCS=CAI; CONSENT=PENDING+987' };

/** The body of a successful answer, or null when it failed, couldn't be reached or took too long. */
async function getText(url, extra) {
    try {
        const response = await fetch(url, { headers: headers(extra), signal: AbortSignal.timeout(timeout) });
        return response.ok ? await response.text() : null;
    } catch {
        return null;
    }
}

function parse(text) {
    try { return JSON.parse(text); } catch { return null; }
}

const text = (e, name) => e && typeof e === 'object' && typeof e[name] === 'string' ? e[name] : null;

// Like getText, but tells a failure apart from an answer.
async function getLyricsText(url) {
    let response;
    try {
        response = await fetch(url, { headers: headers(), signal: AbortSignal.timeout(timeout) });
    } catch (e) {
        throw new MusicUnavailable(!(e?.name === 'TimeoutError' || e?.name === 'AbortError'));
    }
    if (response.status >= 500 || response.status === 429) throw new MusicUnavailable(false);
    try {
        return response.ok ? await response.text() : '[]';
    } catch {
        throw new MusicUnavailable(false);
    }
}

// Math.Round of .NET: halves go to the even number.
function roundEven(x) {
    const r = Math.round(x);
    return Math.abs(x % 1) === 0.5 ? 2 * Math.round(x / 2) : r;
}

export async function searchLyrics(q) {
    const url = `https://lrclib.net/api/search?q=${encodeURIComponent(q)}`;
    let body;
    try {
        body = await getLyricsText(url);
    } catch (e) {
        // LRCLIB is sometimes slow for a moment; a second try usually answers.
        if (!(e instanceof MusicUnavailable) || e.offline) throw e;
        body = await getLyricsText(url);
    }
    const doc = parse(body);
    if (!Array.isArray(doc)) return [];

    const matches = doc.map(toMatch).filter(m => m !== null);
    // The same recording is often uploaded several times; keep one per title, artist and length.
    const seen = new Set();
    return matches.filter(m => {
        const key = `${m.title.toLowerCase()}\u0000${m.artist.toLowerCase()}\u0000${roundEven(m.durationSeconds)}`;
        if (seen.has(key)) return false;
        seen.add(key);
        return true;
    }).slice(0, 8);
}

/** The lyrics with this LRCLIB id, or null when they are gone or have no synced lyrics. */
export async function getLyrics(id) {
    const url = `https://lrclib.net/api/get/${id}`;
    let body;
    try {
        body = await getLyricsText(url);
    } catch (e) {
        if (!(e instanceof MusicUnavailable) || e.offline) throw e;
        body = await getLyricsText(url);
    }
    const doc = parse(body);
    return doc && typeof doc === 'object' && !Array.isArray(doc) ? toMatch(doc) : null;
}

function toMatch(e) {
    const synced = text(e, 'syncedLyrics');
    if (!synced) return null;
    return {
        id: Number.isSafeInteger(e.id) ? e.id : 0,
        title: text(e, 'trackName') ?? '',
        artist: text(e, 'artistName') ?? '',
        album: text(e, 'albumName') ?? '',
        durationSeconds: typeof e.duration === 'number' ? e.duration : 0,
        syncedLyrics: synced
    };
}

export async function getYouTubeVideo(videoId) {
    const url = `https://www.youtube.com/oembed?format=json&url=${encodeURIComponent('https://www.youtube.com/watch?v=' + videoId)}`;
    const body = await getText(url);
    const doc = body === null ? null : parse(body);
    return doc === null ? null : { title: text(doc, 'title') ?? '', author: text(doc, 'author_name') ?? '' };
}

export async function getSpotifyTrack(trackId) {
    const html = await getText(`https://open.spotify.com/track/${trackId}`);
    if (html === null) return null;
    // og:description is "Artist · Album · Song · 1970".
    const title = meta(html, 'og:title');
    const artist = meta(html, 'og:description')?.split('·')[0].trim();
    if (title !== null) return artist ? `${artist} ${title}` : title;
    const m = /<title>(.+?) - (?:song|canción)[^<]*? (?:by|de|por) (.+?) \| Spotify<\/title>/.exec(html);
    return m ? `${decode(m[2])} ${decode(m[1])}` : null;
}

function meta(html, property) {
    const escaped = property.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    const m = new RegExp(`<meta[^>]+property="${escaped}"[^>]+content="([^"]*)"`).exec(html);
    return m ? decode(m[1]) : null;
}

const searchPage = q => getText(`https://www.youtube.com/results?search_query=${encodeURIComponent(q)}`, youTubeHeaders);

export async function findYouTubeVideos(q) {
    const html = await searchPage(q);
    if (html === null) return [];
    const ids = new Set();
    for (const m of html.matchAll(/"videoId":"([\w-]{11})"/g)) {
        ids.add(m[1]);
        if (ids.size === 10) break;
    }
    return [...ids];
}

export async function searchYouTube(q) {
    const html = await searchPage(q);
    return html === null ? [] : parseYouTubeResults(html);
}

/** The results YouTube's search page embeds as <c>var ytInitialData = {…};</c>. */
export function parseYouTubeResults(html) {
    const marker = 'var ytInitialData = ';
    let start = html.indexOf(marker);
    if (start < 0) return [];
    start += marker.length;
    const end = html.indexOf(';</script>', start);
    if (end < 0) return [];
    const doc = parse(html.slice(start, end));
    if (doc === null) return [];

    const results = [];
    collect(doc, results);
    const seen = new Set();
    return results.filter(r => !seen.has(r.id) && seen.add(r.id)).slice(0, 12);
}

function collect(e, results) {
    if (Array.isArray(e)) {
        for (const item of e) collect(item, results);
    } else if (e && typeof e === 'object') {
        for (const [name, value] of Object.entries(e)) {
            const result = name === 'videoRenderer' ? toResult(value) : null;
            if (result) results.push(result);
            else collect(value, results);
        }
    }
}

function toResult(v) {
    const id = text(v, 'videoId');
    if (id?.length !== 11) return null;
    const title = runs(v, 'title');
    if (!title) return null;
    return { id, title, channel: runs(v, 'ownerText'), durationSeconds: seconds(text(v?.lengthText, 'simpleText')) };
}

function runs(e, name) {
    const p = e?.[name];
    if (!p || typeof p !== 'object') return '';
    const simple = text(p, 'simpleText');
    if (simple !== null) return simple;
    return Array.isArray(p.runs) ? p.runs.map(r => text(r, 'text') ?? '').join('') : '';
}

// "4:33", "1:02:10"
function seconds(value) {
    if (value === null) return 0;
    let total = 0;
    for (const part of value.split(':')) {
        if (!/^\s*[+-]?\d+\s*$/.test(part)) return 0;
        total = total * 60 + parseInt(part, 10);
    }
    return total;
}

// The caption links of the watch page need a token now; the ones YouTube's Android app gets don't.
const playerClient = { clientName: 'ANDROID', clientVersion: '20.10.38', androidSdkVersion: 30, hl: 'en' };

export async function getCaptions(videoId, language) {
    let track;
    try {
        const response = await fetch('https://www.youtube.com/youtubei/v1/player?prettyPrint=false', {
            method: 'POST',
            headers: {
                ...headers(),
                'User-Agent': 'com.google.android.youtube/20.10.38 (Linux; U; Android 11) gzip',
                'Content-Type': 'application/json; charset=utf-8'
            },
            body: JSON.stringify({ context: { client: playerClient }, videoId }),
            signal: AbortSignal.timeout(timeout)
        });
        if (!response.ok) return [];
        track = captionTrack(await response.json(), language);
    } catch {
        return [];
    }
    if (track === null) return [];
    const xml = await getText(track + '&fmt=3');
    return xml === null ? [] : parseCaptions(xml);
}

/** The link of the captions in the language: written ones first, then auto-generated ("asr"). */
function captionTrack(player, language) {
    const tracks = player?.captions?.playerCaptionsTracklistRenderer?.captionTracks;
    if (!Array.isArray(tracks)) return null;
    const prefix = (language + '-').toLowerCase();
    const matching = tracks.filter(t => {
        const code = text(t, 'languageCode');
        return code !== null && (code === language || code.toLowerCase().startsWith(prefix));
    });
    // A stable sort, like OrderBy.
    matching.sort((a, b) => (text(a, 'kind') === 'asr' ? 1 : 0) - (text(b, 'kind') === 'asr' ? 1 : 0));
    return matching.map(t => text(t, 'baseUrl')).find(u => u !== null) ?? null;
}

/**
 * Words of YouTube's timedtext format 3: <p t="ms"> paragraphs, with <s t="ms from p"> words in auto-generated ones.
 * Sound labels ("[Music]") are left out.
 */
export function parseCaptions(xml) {
    const words = [];
    const add = (t, value) => {
        for (const w of decode(value.replace(/<[^>]*>/g, '')).split(/\s+/)) if (w) words.push({ start: t, text: w });
    };
    for (const p of xml.matchAll(/<p\b([^>]*?)(?:\/>|>([\s\S]*?)<\/p>)/g)) {
        const pt = number(attribute(p[1], 't'));
        if (pt === null) continue;
        const body = p[2] ?? '';
        const parts = [...body.matchAll(/<s\b([^>]*?)(?:\/>|>([\s\S]*?)<\/s>)/g)];
        if (parts.length === 0) {
            add(pt / 1000, body);
            continue;
        }
        for (const s of parts) add((pt + (number(attribute(s[1], 't')) ?? 0)) / 1000, s[2] ?? '');
    }
    return words.filter(w => !w.text.includes('[') && !w.text.includes(']'));
}

function attribute(attributes, name) {
    const m = new RegExp(`(?:^|\\s)${name}\\s*=\\s*(?:"([^"]*)"|'([^']*)')`).exec(attributes);
    return m ? decode(m[1] ?? m[2]) : null;
}

function number(value) {
    if (value === null || value.trim() === '') return null;
    const n = Number(value);
    return Number.isFinite(n) ? n : null;
}

const entities = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: '\u00a0' };

/** Decodes HTML/XML character references ("&amp;", "&#39;", "&#x27;"). */
function decode(value) {
    return value.replace(/&(#x[0-9a-f]+|#\d+|[a-z]+);/gi, (all, code) => {
        if (code[0] === '#') {
            const n = code[1] === 'x' || code[1] === 'X' ? parseInt(code.slice(2), 16) : parseInt(code.slice(1), 10);
            return n >= 0 && n <= 0x10ffff ? String.fromCodePoint(n) : all;
        }
        return entities[code.toLowerCase()] ?? all;
    });
}
