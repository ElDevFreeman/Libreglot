import { cached, day, findYouTubeVideos, json, query } from '../../_lib/music.js';

export const onRequestGet = context => {
    const q = query(context.request).get('q') ?? '';
    if (q.length === 0 || q.length > 200) return json([]);
    return cached(context, day, () => findYouTubeVideos(q));
};
