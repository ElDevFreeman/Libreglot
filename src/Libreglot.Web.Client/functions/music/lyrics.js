import { cached, day, json, MusicUnavailable, query, searchLyrics } from '../_lib/music.js';

export const onRequestGet = context => {
    const q = query(context.request).get('q') ?? '';
    if (q.length === 0 || q.length > 200) return json([]);
    return cached(context, day, async () => {
        try {
            return await searchLyrics(q);
        } catch (e) {
            if (e instanceof MusicUnavailable) return json(null, 503);
            throw e;
        }
    });
};
