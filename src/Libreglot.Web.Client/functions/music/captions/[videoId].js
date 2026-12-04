import { cached, day, getCaptions, isId, json, query } from '../../_lib/music.js';

export const onRequestGet = context => {
    const videoId = context.params.videoId;
    const lang = query(context.request).get('lang') ?? '';
    if (!isId(videoId) || lang.length === 0 || lang.length > 10) return json([]);
    return cached(context, 7 * day, () => getCaptions(videoId, lang));
};
