mergeInto(LibraryManager.library, {
    /*
        Unity's own three questions about a sound clip, answered without its console message.

        The player asks a clip's length, its channels and its rate as soon as the clip exists, while the browser is still
        decoding it. Unity's web audio library (Audio.js) answers 0 samples and 0 channels then, which the player expects,
        and also writes "Trying to get length of sound which is not loaded yet." and "Trying to get metadata of sound which
        is not loaded." to the console, for every sound the game loads. These are the same functions with the
        same answers; only a clip still being decoded is answered here, everything else by the clip itself.

        They take the place of Unity's under the same names. Their signatures (the clip's length is a pointer-sized number,
        the metadata a pointer) and their proxying are Unity's own entries, which stay in the library: a second __sig for a
        name is a warning at link.
    */
    JS_Sound_GetLength: function (bufferInstance) {
        if (WEBAudio.audioWebEnabled == 0)
            return 0;

        var soundClip = WEBAudio.audioInstances[bufferInstance];

        // An uncompressed clip has a buffer field, empty until the browser has decoded it; a compressed one has none.
        if (!soundClip || ('buffer' in soundClip && !soundClip.buffer))
            return 0;

        return soundClip.getLength();
    },

    JS_Sound_GetMetaData__deps: ['$WEBAudio', 'JS_Sound_GetAudioContextSampleRate'],
    JS_Sound_GetMetaData: function (bufferInstance, metaData) {
        metaData = {{{ ptrToIdx('metaData', 2) }}};
        var soundClip = WEBAudio.audioWebEnabled == 0 ? null : WEBAudio.audioInstances[bufferInstance];

        if (!soundClip) {
            HEAPU32[metaData] = 0;
            HEAPU32[metaData + 1] = 0;
            return false;
        }

        var decoding = 'buffer' in soundClip && !soundClip.buffer;
        HEAPU32[metaData] = decoding ? 0 : soundClip.getNumberOfChannels();
        HEAPU32[metaData + 1] = decoding ? _JS_Sound_GetAudioContextSampleRate() : soundClip.getFrequency();

        return true;
    },

    JS_Sound_GetAudioBufferSampleRate__deps: ['$WEBAudio', 'JS_Sound_GetAudioContextSampleRate'],
    JS_Sound_GetAudioBufferSampleRate: function (soundInstance) {
        var instance = WEBAudio.audioWebEnabled == 0 ? null : WEBAudio.audioInstances[soundInstance];

        // The number is a clip's, or a channel's that is playing one.
        var soundClip = instance && (typeof instance.getFrequency === 'function' ? instance : instance.soundClip);
        if (!soundClip)
            return WEBAudio.FAKEMOD_SAMPLERATE;

        return 'buffer' in soundClip && !soundClip.buffer ? _JS_Sound_GetAudioContextSampleRate() : soundClip.getFrequency();
    }
});
