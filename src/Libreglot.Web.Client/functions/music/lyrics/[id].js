import { getLyrics, json, MusicUnavailable } from '../../_lib/music.js';

// Not cached: the lyrics only pass through on their way to the learner's device.
export const onRequestGet = async context => {
    const id = context.params.id;
    if (typeof id !== 'string' || !/^[1-9]\d{0,15}$/.test(id)) return json(null, 404);
    try {
        const lyrics = await getLyrics(id);
        return lyrics === null ? json(null, 404) : json(lyrics);
    } catch (e) {
        if (e instanceof MusicUnavailable) return json(null, 503);
        throw e;
    }
};
