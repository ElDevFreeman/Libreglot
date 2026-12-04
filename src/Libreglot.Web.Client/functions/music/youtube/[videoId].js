import { cached, day, getYouTubeVideo, isId, json } from '../../_lib/music.js';

export const onRequestGet = context => {
    const videoId = context.params.videoId;
    if (!isId(videoId)) return json(null, 404);
    return cached(context, 7 * day, async () => await getYouTubeVideo(videoId) ?? json(null, 404));
};
