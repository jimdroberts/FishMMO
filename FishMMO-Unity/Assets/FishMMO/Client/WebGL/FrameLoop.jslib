mergeInto(LibraryManager.library, {
    /*
        The game loop on the browser's animation frames, with the frame-rate cap as "every Nth display frame".

        With Application.targetFrameRate set, Unity's web player schedules each frame with setTimeout (Emscripten's
        timing mode 0), out of step with the display. In Firefox (159) that showed as the picture snapping
        back: recorded at 40 fps, ten frames were pixel-identical to the frame two or three before while differing from
        the one just before, so the canvas was presenting textures out of order, and the camera, the character and
        everything else jumped back about 80 ms and forward again. Drawing inside the browser's own frame update (mode 1,
        requestAnimationFrame) leaves nothing to race. Emscripten's animation-frame scheduler skips all but every Nth
        frame when its interval is N, so a cap needs no timer: N = floor(display rate / cap), never below 1, so the
        game never runs slower than the cap (the cap's floor is the tick rate).

        The display rate is measured by the page before the game starts (TemplateData/fishmmo-display-rate.js:
        window.fishMMODisplayHz); until it is known 60 is assumed, and the cap is applied again when it arrives.
        Applied once more on the next animation frame, in case the player sets its own timing after this call.
    */
    /*
        Without animation frames (a background tab, a minimised window, a display asleep) the browser sends none, and a
        loop on them stops outright, network and all; the old timer loop kept going, throttled. So a watchdog notes each
        animation frame, and when none has come for half a second it moves the loop onto a 100 ms timer (the browser
        throttles that further in a background tab, as it did the old loop), and back onto animation frames with the
        first frame that comes again.
    */
    $FishFrameLoop__deps: ['emscripten_set_main_loop_timing'],
    $FishFrameLoop: {
        cap: 0,
        lastFrame: 0,
        onTimer: false,
        watching: false,
        interval: function () {
            var hz = (typeof window !== 'undefined' && window.fishMMODisplayHz) || 60;
            var cap = FishFrameLoop.cap;
            return cap > 0 ? Math.max(1, Math.floor(hz / cap)) : 1;
        },
        apply: function () {
            if (FishFrameLoop.onTimer) {
                _emscripten_set_main_loop_timing(0, 100);
            } else {
                _emscripten_set_main_loop_timing(1, FishFrameLoop.interval());
            }
        },
        watch: function () {
            if (FishFrameLoop.watching || typeof window === 'undefined') {
                return;
            }
            FishFrameLoop.watching = true;
            FishFrameLoop.lastFrame = performance.now();
            var frame = function () {
                FishFrameLoop.lastFrame = performance.now();
                if (FishFrameLoop.onTimer) {
                    FishFrameLoop.onTimer = false;
                    FishFrameLoop.apply();
                }
                window.requestAnimationFrame(frame);
            };
            window.requestAnimationFrame(frame);
            window.setInterval(function () {
                if (!FishFrameLoop.onTimer && performance.now() - FishFrameLoop.lastFrame > 500) {
                    FishFrameLoop.onTimer = true;
                    FishFrameLoop.apply();
                }
            }, 250);
        }
    },

    /*
        Only Firefox needs the loop on animation frames: it is the browser that presented the canvas out of order under
        the timer loop. Every other browser keeps Unity's own loop (Application.targetFrameRate), which is not tied to
        the display and runs as fast as the cap allows (Chrome measured 160 fps on a 60 Hz panel).
    */
    FishMMOFrameLoopOnAnimationFrames__sig: 'i',
    FishMMOFrameLoopOnAnimationFrames: function () {
        return (typeof navigator !== 'undefined' && /firefox/i.test(navigator.userAgent || '')) ? 1 : 0;
    },

    /*
        Frames the player runs straight from an input event.

        On Ctrl or Cmd with C or X, Unity runs a whole frame inside the key event (PreemptScheduledUnityFrame), so the
        game has put the selected text in the copy buffer before the browser's copy event, which follows at once, reads
        it. It does the same on a touch while the on-screen keyboard is open. A frame is entered through an import that
        suspends (JS_CallAsLongAsNoExceptionsSeen), and a browser with JavaScript promise integration refuses that import
        unless the call into the player was made through WebAssembly.promising. Unity's main loop is; its event handlers are
        not. So the frame never ran, the event threw a SuspendError, and the copy took the text of the copy before.

        For those events only, the player is entered through WebAssembly.promising. The frame still runs within the event:
        the call returns to the browser only when the player first waits, which is after the frame. What the handler
        answers (whether to prevent the browser's default) is then not known in time, so it is given here, as Unity's
        handlers answer it: 0 for these keys, 1 for a touch starting or ending. Every other event is left as it was.
    */
    $FishEventFrames__deps: ['$JSEvents', '$getWasmTableEntry', '$handleException'],
    $FishEventFrames__postset: 'FishEventFrames.install();',
    $FishEventFrames: {
        runsFrame: function (event) {
            switch (event.type) {
                case 'keydown':
                case 'keyup':
                    return (event.ctrlKey || event.metaKey) && (event.keyCode === 67 || event.keyCode === 88);
                case 'touchstart':
                case 'touchend':
                    return true;
                default:
                    return false;
            }
        },
        wrap: function (handle) {
            return function (event) {
                if (!FishEventFrames.runsFrame(event)) {
                    return handle(event);
                }
                var answer = event.type === 'touchstart' || event.type === 'touchend' ? 1 : 0;
                var tableEntry = getWasmTableEntry;
                // The handler looks its callback up in the table and calls it. Only that first lookup is replaced: the
                // frame looks up callbacks of its own.
                getWasmTableEntry = function (pointer) {
                    getWasmTableEntry = tableEntry;
                    var callback = WebAssembly['promising'](tableEntry(pointer));
                    return function () {
                        callback.apply(null, arguments).catch(handleException);
                        return answer;
                    };
                };
                try {
                    return handle(event);
                } finally {
                    getWasmTableEntry = tableEntry;
                }
            };
        },
        install: function () {
            // Without promise integration nothing suspends (Unity puts plain stand-ins in place and marks them).
            if (typeof WebAssembly['promising'] !== 'function' || WebAssembly['JSPI_emulated']) {
                return;
            }
            var register = JSEvents.registerOrRemoveHandler;
            JSEvents.registerOrRemoveHandler = function (eventHandler) {
                if (eventHandler.callbackfunc && /^(key(down|up)|touch(start|end))$/.test(eventHandler.eventTypeString)) {
                    eventHandler.handlerFunc = FishEventFrames.wrap(eventHandler.handlerFunc);
                }
                return register(eventHandler);
            };
        }
    },

    FishMMOSetFrameCap__deps: ['$FishFrameLoop', '$FishEventFrames', 'emscripten_set_main_loop_timing'],
    FishMMOSetFrameCap__sig: 'vi',
    FishMMOSetFrameCap: function (framesPerSecond) {
        FishFrameLoop.cap = framesPerSecond;
        FishFrameLoop.apply();
        FishFrameLoop.watch();
        if (typeof window !== 'undefined') {
            window.requestAnimationFrame(FishFrameLoop.apply);
            // When the page's measurement of the display finishes after this, it calls back.
            window.fishMMOOnDisplayHz = FishFrameLoop.apply;
        }
    }
});
