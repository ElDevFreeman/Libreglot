import { json, MusicUnavailable, query, searchLyrics } from '../../_lib/music.js';

// Not cached: the lyrics only pass through on their way to the learner's device.
export const onRequestGet = async context => {
    const q = query(context.request).get('q') ?? '';
    if (q.length === 0 || q.length > 200) return json([]);
    try {
        return json(await searchLyrics(q));
    } catch (e) {
        if (e instanceof MusicUnavailable) return json(null, 503);
        throw e;
    }
};
