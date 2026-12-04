import { cached, day, getSpotifyTrack, isId, json } from '../../_lib/music.js';

export const onRequestGet = context => {
    const trackId = context.params.trackId;
    if (!isId(trackId)) return json(null, 404);
    return cached(context, 7 * day, async () => await getSpotifyTrack(trackId) ?? json(null, 404));
};
