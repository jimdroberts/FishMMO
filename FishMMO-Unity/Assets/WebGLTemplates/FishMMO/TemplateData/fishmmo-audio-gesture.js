// Holds AudioContext.resume() back until the visitor has interacted with the page. Browsers refuse to start audio before
// a user gesture, and Unity's web audio retries resume() every 400 ms until it is allowed to; Chromium browsers print
// "The AudioContext was not allowed to start" for every refused attempt (about 75 in the first 30 seconds). Before a
// gesture this answers resume() with a promise that resolves and leaves the context suspended, which is exactly what the
// browser would have done, minus the warning. From the first gesture on, every call goes to the real resume(), so
// Unity's own mousedown/touchstart handler and its retry start the audio as before. Browsers without
// navigator.userActivation get the real resume() every time.
(function () {
  "use strict";
  var AC = window.AudioContext || window.webkitAudioContext;
  var activation = navigator.userActivation;
  if (!AC || !activation || typeof AC.prototype.resume !== "function") return;
  var resume = AC.prototype.resume;
  AC.prototype.resume = function () {
    if (!activation.hasBeenActive && this.state === "suspended") return Promise.resolve();
    return resume.apply(this, arguments);
  };
})();
