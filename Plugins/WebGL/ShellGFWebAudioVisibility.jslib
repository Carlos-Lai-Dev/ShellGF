mergeInto(LibraryManager.library, {
  ShellGFWebAudio_RegisterVisibilityMute: function () {
    try {
      if (window.__shellgfAudioVisibilityRegistered) return;
      window.__shellgfAudioVisibilityRegistered = true;

      // Install a native WebAudio master DynamicsCompressor limiter so overlapping BGM + SFX can never hard-clip (> 0 dBFS).
      if (typeof AudioNode !== 'undefined' && AudioNode.prototype && !AudioNode.prototype.__shellgfLimiterPatched) {
        var origConnect = AudioNode.prototype.connect;
        AudioNode.prototype.__shellgfLimiterPatched = true;
        AudioNode.prototype.connect = function (dest) {
          try {
            var ctx = typeof WEBAudio !== 'undefined' ? WEBAudio.audioContext : null;
            if (ctx && dest === ctx.destination) {
              if (!ctx.__shellgfLimiter && typeof ctx.createDynamicsCompressor === 'function') {
                try {
                  var limiter = ctx.createDynamicsCompressor();
                  limiter.threshold.value = -6;
                  limiter.knee.value = 12;
                  limiter.ratio.value = 12;
                  limiter.attack.value = 0.002;
                  limiter.release.value = 0.12;
                  origConnect.call(limiter, ctx.destination);
                  ctx.__shellgfLimiter = limiter;
                } catch (e) {}
              }
              if (ctx.__shellgfLimiter && this !== ctx.__shellgfLimiter) {
                var args = Array.prototype.slice.call(arguments);
                args[0] = ctx.__shellgfLimiter;
                return origConnect.apply(this, args);
              }
            }
          } catch (e) {}
          return origConnect.apply(this, arguments);
        };
      }

      function syncAudioContext(hidden) {
        try {
          if (typeof WEBAudio === 'undefined' || !WEBAudio.audioContext) return;
          var ctx = WEBAudio.audioContext;
          if (hidden) {
            if (ctx.state === 'running') {
              ctx.suspend().catch(function () {});
            }
          } else {
            if (ctx.state === 'suspended') {
              ctx.resume().catch(function () {});
            }
          }
        } catch (e) {}
      }

      document.addEventListener('visibilitychange', function () {
        syncAudioContext(document.hidden);
      });
      window.addEventListener('pagehide', function () {
        syncAudioContext(true);
      });
      window.addEventListener('pageshow', function () {
        syncAudioContext(false);
      });
    } catch (e) {}
  },

  ShellGFWebGL_NotifyFirstScreenReady: function () {
    try {
      if (typeof window.__shellgfOnFirstScreenReady === 'function') {
        window.__shellgfOnFirstScreenReady();
      }
    } catch (e) {}
  },

  ShellGFWebGL_NotifyStartupError: function (msgPtr) {
    try {
      var msg = '';
      if (msgPtr) {
        if (typeof UTF8ToString === 'function') msg = UTF8ToString(msgPtr);
        else if (typeof Pointer_stringify === 'function') msg = Pointer_stringify(msgPtr);
      }
      if (typeof window.__shellgfShowError === 'function') {
        window.__shellgfShowError(msg || '游戏初始化失败');
      }
    } catch (e) {}
  }
});
