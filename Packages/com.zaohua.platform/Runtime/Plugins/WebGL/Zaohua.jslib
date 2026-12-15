mergeInto(LibraryManager.library, {
  $ZaohuaBridge: {
    protocol: 'zaohua-offline-v2',
    contractVersion: 3,
    receiver: '__ZaohuaPlatformRuntime',
    supportedCapabilities: [
      'game.loading',
      'game.lifecycle',
      'user.current',
      'storage',
      'studio.logging'
    ],
    capabilities: {},
    initialized: false,
    initialization: null,
    listener: null,
    lifecycleRegistered: false,
    lifecyclePaused: false,
    lifecycleSequence: 0,
    lifecyclePending: {},
    removePause: null,
    removeResume: null,
    loadedReported: false,
    fpsFrame: 0,
    fpsLastFrame: 0,
    fpsWindowStart: 0,
    fpsFrames: 0,
    fpsMinimum: 0,
    fpsMaximum: 0,
    fpsAverage: 0,
    fpsWindows: 0,
    fpsIntervalMs: 300,

    platform: function () {
      return window.PlatformClient || window.FXclient || {};
    },

    sessionId: function () {
      if (window.__ZAOHUA_OFFLINE_SESSION__) return window.__ZAOHUA_OFFLINE_SESSION__;
      try {
        return new URLSearchParams(location.search).get('zaohuaSession') || '';
      } catch (_) {
        return '';
      }
    },

    errorMessage: function (error) {
      if (error && typeof error.message === 'string') return error.message;
      return String(error);
    },

    parseOptionalJson: function (json) {
      if (json === null || json === undefined || json === '') return undefined;
      return JSON.parse(json);
    },

    stringifyValue: function (value) {
      var json = JSON.stringify(value === undefined ? null : value);
      return json === undefined ? 'null' : json;
    },

    sendToUnity: function (value) {
      SendMessage(this.receiver, 'OnBridgeMessage', JSON.stringify(value));
    },

    succeed: function (requestId, payload) {
      this.sendToUnity({
        requestId: requestId,
        type: 'success',
        payload: this.stringifyValue(payload)
      });
    },

    fail: function (requestId, error) {
      this.sendToUnity({
        requestId: requestId,
        type: 'error',
        error: this.errorMessage(error)
      });
    },

    report: function (type, payload, requestId) {
      var sessionId = this.sessionId();
      if (!sessionId || window.parent === window) return;
      var envelope = {
        protocol: this.protocol,
        contractVersion: this.contractVersion,
        sessionId: sessionId,
        type: type
      };
      if (requestId) envelope.requestId = requestId;
      if (payload !== undefined) envelope.payload = payload;
      window.parent.postMessage(envelope, location.origin);
    },

    isEmbeddedGame: function () {
      return window.self !== window.top
        || !!(window.KubeeGameBridge && typeof window.KubeeGameBridge.postMessage === 'function');
    },

    reportFpsStats: function (stats) {
      var message = { type: 'VAG_FPS_STATS', payload: stats };
      if (window.KubeeGameBridge && typeof window.KubeeGameBridge.postMessage === 'function') {
        try {
          window.KubeeGameBridge.postMessage(JSON.stringify(message));
        } catch (error) {
          if (window.console && typeof window.console.warn === 'function') {
            window.console.warn('KubeeGameBridge.postMessage failed', error);
          }
        }
        return;
      }
      if (window.self !== window.top) window.parent.postMessage(message, '*');
    },

    requireCapability: function (capability) {
      if (!this.initialized) throw new Error('Call Zaohua.InitializeAsync before using platform APIs');
      if (!this.capabilities[capability]) {
        throw new Error('The capability was not declared: ' + capability);
      }
    },

    normalizeCapabilities: function (value) {
      if (!Array.isArray(value)) throw new Error('Capabilities must be an array');
      var result = [];
      for (var index = 0; index < value.length; index += 1) {
        var capability = value[index];
        if (this.supportedCapabilities.indexOf(capability) < 0) {
          throw new Error('Unsupported capability: ' + capability);
        }
        if (result.indexOf(capability) < 0) result.push(capability);
      }
      return result;
    },

    normalizeUser: function (value) {
      value = value || {};
      var firstString = function () {
        for (var index = 0; index < arguments.length; index += 1) {
          if (typeof arguments[index] === 'string' && arguments[index].length > 0) {
            return arguments[index];
          }
        }
        return '';
      };
      var user = {
        id: firstString(value.userId, value.id, value.openid, 'anonymous'),
        name: firstString(value.nickname, value.name, 'Anonymous Player')
      };
      var avatar = firstString(value.avatar);
      if (avatar) user.avatar = avatar;
      return user;
    },

    getCurrentUser: function () {
      var client = this.platform();
      var operation = typeof client.getUserInfo === 'function'
        ? client.getUserInfo()
        : Promise.resolve(null);
      var bridge = this;
      return Promise.resolve(operation).then(function (value) {
        var user = bridge.normalizeUser(value);
        bridge.report('user.current.succeeded', user);
        return user;
      });
    },

    validateStorage: function () {
      var client = this.platform();
      if (typeof client.saveCloudData !== 'function' || typeof client.getCloudData !== 'function') {
        return Promise.resolve();
      }
      var bridge = this;
      var key = '__zaohua_validation__:' + (this.sessionId() || 'online');
      var expected = {
        contractVersion: this.contractVersion,
        nonce: String(Date.now()) + '-' + String(Math.random())
      };
      return Promise.resolve(client.saveCloudData(key, expected))
        .then(function () { return client.getCloudData(key); })
        .then(function (actual) {
          if (JSON.stringify(actual) !== JSON.stringify(expected)) {
            throw new Error('Storage round trip returned a different value');
          }
          bridge.report('storage.roundtrip.succeeded');
        });
    },

    log: function (level, message, detail) {
      var studio = window.DukoStudio || {};
      if (typeof studio.log === 'function') studio.log(level, message, detail);
      else if (window.console && typeof window.console[level] === 'function') {
        window.console[level](message, detail);
      }
      this.report(level === 'error' ? 'studio.error' : 'studio.log', {
        level: level,
        message: message,
        detail: detail
      });
    },

    ensureRuntime: function () {
      if (this.listener) return;
      var bridge = this;
      this.listener = function (event) {
        var message = event.data;
        if (message && message.type === 'VAG_START_FPS') {
          bridge.startFps(message.payload && message.payload.intervalMs);
          return;
        }
        if (message && message.type === 'VAG_STOP_FPS') {
          bridge.stopFps();
          return;
        }
        var sessionId = bridge.sessionId();
        if (!sessionId || event.source !== window.parent || event.origin !== location.origin) return;
        if (!message || message.protocol !== bridge.protocol) return;
        if (message.contractVersion !== bridge.contractVersion || message.sessionId !== sessionId) return;
        if (!message.requestId || !bridge.lifecycleRegistered) return;
        if (message.type === 'lifecycle.pause.request') {
          bridge.dispatchLifecycle(true, message.requestId, true);
        } else if (message.type === 'lifecycle.resume.request') {
          bridge.dispatchLifecycle(false, message.requestId, true);
        }
      };
      window.addEventListener('message', this.listener);
      if (this.isEmbeddedGame() && typeof requestAnimationFrame === 'function') this.startFps(300);
    },

    resetFps: function () {
      this.fpsLastFrame = 0;
      this.fpsWindowStart = 0;
      this.fpsFrames = 0;
      this.fpsMinimum = 0;
      this.fpsMaximum = 0;
      this.fpsAverage = 0;
      this.fpsWindows = 0;
    },

    startFps: function (intervalMs) {
      if (typeof intervalMs === 'number' && intervalMs > 0) this.fpsIntervalMs = intervalMs;
      this.resetFps();
      if (this.fpsFrame) return;
      var bridge = this;
      var tick = function (timestamp) {
        if (!bridge.fpsFrame) return;
        if (!bridge.fpsWindowStart) {
          bridge.fpsWindowStart = timestamp;
          bridge.fpsLastFrame = timestamp;
        }
        var frameTime = timestamp - bridge.fpsLastFrame;
        bridge.fpsLastFrame = timestamp;
        bridge.fpsFrames += 1;
        var elapsed = timestamp - bridge.fpsWindowStart;
        if (elapsed >= bridge.fpsIntervalMs) {
          var fps = bridge.fpsFrames / (elapsed / 1000);
          bridge.fpsMinimum = bridge.fpsWindows === 0
            ? fps
            : Math.min(bridge.fpsMinimum, fps);
          bridge.fpsMaximum = Math.max(bridge.fpsMaximum, fps);
          bridge.fpsWindows += 1;
          bridge.fpsAverage += (fps - bridge.fpsAverage) / bridge.fpsWindows;
          var round = function (number) { return Math.round(number * 10) / 10; };
          bridge.reportFpsStats({
            fps: round(fps),
            avg: round(bridge.fpsAverage),
            min: round(bridge.fpsMinimum),
            max: round(bridge.fpsMaximum),
            frameTimeMs: round(frameTime),
            timestamp: Date.now()
          });
          bridge.fpsFrames = 0;
          bridge.fpsWindowStart = timestamp;
        }
        bridge.fpsFrame = requestAnimationFrame(tick);
      };
      this.fpsFrame = requestAnimationFrame(tick);
    },

    stopFps: function () {
      if (this.fpsFrame && typeof cancelAnimationFrame === 'function') {
        cancelAnimationFrame(this.fpsFrame);
      }
      this.fpsFrame = 0;
      this.resetFps();
    },

    dispatchLifecycle: function (paused, requestId, offline) {
      if (!this.lifecycleRegistered) return;
      var id = requestId || ('online-' + (++this.lifecycleSequence));
      if (this.lifecyclePending[id]) return;
      this.lifecyclePending[id] = { offline: offline === true, paused: paused };
      this.sendToUnity({
        type: 'lifecycle',
        lifecycleRequestId: id,
        paused: paused
      });
    },

    registerOnlineLifecycle: function () {
      if (!this.initialized || !this.lifecycleRegistered) return;
      if (typeof this.removePause === 'function') this.removePause();
      if (typeof this.removeResume === 'function') this.removeResume();
      this.removePause = null;
      this.removeResume = null;
      var game = this.platform().game || {};
      var bridge = this;
      if (typeof game.onPause === 'function') {
        this.removePause = game.onPause(function () { bridge.dispatchLifecycle(true, null, false); });
      }
      if (typeof game.onResume === 'function') {
        this.removeResume = game.onResume(function () { bridge.dispatchLifecycle(false, null, false); });
      }
    },

    initialize: function (capabilitiesJson) {
      if (this.initialization) return this.initialization;
      this.ensureRuntime();
      var capabilities = this.normalizeCapabilities(JSON.parse(capabilitiesJson));
      var bridge = this;
      var client = this.platform();
      var studio = window.DukoStudio || {};
      // Preview/host injects PlatformClient; call its initialize so game.loading/loaded work.
      var boot = typeof client.initialize === 'function'
        ? Promise.resolve(client.initialize({ capabilities: capabilities }))
        : Promise.resolve(
            client.bridge && typeof client.bridge.ping === 'function'
              ? client.bridge.ping()
              : undefined
          ).then(function () {
            return typeof studio.ping === 'function' ? studio.ping() : undefined;
          }).then(function () {
            bridge.report('sdk.initialized', { capabilities: capabilities });
          });
      this.initialization = boot
        .then(function () {
          bridge.capabilities = {};
          for (var index = 0; index < capabilities.length; index += 1) {
            bridge.capabilities[capabilities[index]] = true;
          }
          bridge.initialized = true;
          bridge.registerOnlineLifecycle();
          // PlatformClient.initialize already runs capability probes when present.
          if (typeof client.initialize === 'function') return undefined;
          var probes = Promise.resolve();
          if (bridge.capabilities['user.current']) {
            probes = probes.then(function () { return bridge.getCurrentUser(); });
          }
          if (bridge.capabilities.storage) {
            probes = probes.then(function () { return bridge.validateStorage(); });
          }
          if (bridge.capabilities['studio.logging']) {
            probes = probes.then(function () {
              bridge.log('debug', 'Zaohua Studio logging connected', undefined);
            });
          }
          return probes;
        });
      return this.initialization;
    },

    shutdown: function () {
      if (this.listener) window.removeEventListener('message', this.listener);
      this.listener = null;
      if (typeof this.removePause === 'function') this.removePause();
      if (typeof this.removeResume === 'function') this.removeResume();
      this.removePause = null;
      this.removeResume = null;
      this.stopFps();
      this.lifecyclePending = {};
      this.lifecycleRegistered = false;
      this.initialized = false;
      this.initialization = null;
      this.capabilities = {};
      this.loadedReported = false;
    }
  },

  $ZaohuaBridge__postset: 'ZaohuaBridge.ensureRuntime();',

  Zaohua_Initialize__deps: ['$ZaohuaBridge'],
  Zaohua_Initialize: function (capabilitiesPointer, requestId) {
    var capabilitiesJson = UTF8ToString(capabilitiesPointer);
    ZaohuaBridge.initialize(capabilitiesJson)
      .then(function () { ZaohuaBridge.succeed(requestId, null); })
      .catch(function (error) {
        ZaohuaBridge.report('runtime.error', {
          message: ZaohuaBridge.errorMessage(error),
          source: 'initialize'
        });
        ZaohuaBridge.fail(requestId, error);
        ZaohuaBridge.initialization = null;
        ZaohuaBridge.initialized = false;
      });
  },

  Zaohua_GameLoading__deps: ['$ZaohuaBridge'],
  Zaohua_GameLoading: function (detailPointer) {
    try {
      ZaohuaBridge.requireCapability('game.loading');
      var detail = detailPointer ? ZaohuaBridge.parseOptionalJson(UTF8ToString(detailPointer)) : undefined;
      var game = ZaohuaBridge.platform().game || {};
      if (typeof game.loading === 'function') game.loading(detail);
      ZaohuaBridge.report('game.loading', detail);
    } catch (error) {
      ZaohuaBridge.report('runtime.error', {
        message: ZaohuaBridge.errorMessage(error),
        source: 'game.loading'
      });
    }
  },

  Zaohua_GameLoaded__deps: ['$ZaohuaBridge'],
  Zaohua_GameLoaded: function () {
    if (ZaohuaBridge.loadedReported) return;
    try {
      ZaohuaBridge.requireCapability('game.loading');
      var game = ZaohuaBridge.platform().game || {};
      if (typeof game.loaded === 'function') game.loaded();
      ZaohuaBridge.loadedReported = true;
      ZaohuaBridge.report('game.loaded');
    } catch (error) {
      ZaohuaBridge.report('runtime.error', {
        message: ZaohuaBridge.errorMessage(error),
        source: 'game.loaded'
      });
    }
  },

  Zaohua_GetCurrentUser__deps: ['$ZaohuaBridge'],
  Zaohua_GetCurrentUser: function (requestId) {
    try {
      ZaohuaBridge.requireCapability('user.current');
      ZaohuaBridge.getCurrentUser()
        .then(function (user) { ZaohuaBridge.succeed(requestId, user); })
        .catch(function (error) { ZaohuaBridge.fail(requestId, error); });
    } catch (error) {
      ZaohuaBridge.fail(requestId, error);
    }
  },

  Zaohua_StorageGet__deps: ['$ZaohuaBridge'],
  Zaohua_StorageGet: function (keyPointer, requestId) {
    try {
      ZaohuaBridge.requireCapability('storage');
      var key = UTF8ToString(keyPointer);
      var client = ZaohuaBridge.platform();
      var operation = typeof client.getCloudData === 'function'
        ? client.getCloudData(key)
        : Promise.resolve(undefined);
      Promise.resolve(operation)
        .then(function (value) { ZaohuaBridge.succeed(requestId, value); })
        .catch(function (error) { ZaohuaBridge.fail(requestId, error); });
    } catch (error) {
      ZaohuaBridge.fail(requestId, error);
    }
  },

  Zaohua_StorageSet__deps: ['$ZaohuaBridge'],
  Zaohua_StorageSet: function (keyPointer, jsonPointer, requestId) {
    try {
      ZaohuaBridge.requireCapability('storage');
      var key = UTF8ToString(keyPointer);
      var value = JSON.parse(UTF8ToString(jsonPointer));
      var client = ZaohuaBridge.platform();
      var operation = typeof client.saveCloudData === 'function'
        ? client.saveCloudData(key, value)
        : Promise.resolve();
      Promise.resolve(operation)
        .then(function () { ZaohuaBridge.succeed(requestId, null); })
        .catch(function (error) { ZaohuaBridge.fail(requestId, error); });
    } catch (error) {
      ZaohuaBridge.fail(requestId, error);
    }
  },

  Zaohua_Log__deps: ['$ZaohuaBridge'],
  Zaohua_Log: function (levelPointer, messagePointer, detailPointer) {
    try {
      ZaohuaBridge.requireCapability('studio.logging');
      var level = UTF8ToString(levelPointer);
      if (['debug', 'info', 'warn', 'error'].indexOf(level) < 0) {
        throw new Error('Unsupported Studio log level: ' + level);
      }
      var message = UTF8ToString(messagePointer);
      var detail = detailPointer ? ZaohuaBridge.parseOptionalJson(UTF8ToString(detailPointer)) : undefined;
      ZaohuaBridge.log(level, message, detail);
    } catch (error) {
      ZaohuaBridge.report('runtime.error', {
        message: ZaohuaBridge.errorMessage(error),
        source: 'studio.log'
      });
    }
  },

  Zaohua_RegisterLifecycle__deps: ['$ZaohuaBridge'],
  Zaohua_RegisterLifecycle: function (registered, paused) {
    ZaohuaBridge.lifecycleRegistered = registered !== 0;
    ZaohuaBridge.lifecyclePaused = paused !== 0;
    if (!ZaohuaBridge.lifecycleRegistered) {
      if (typeof ZaohuaBridge.removePause === 'function') ZaohuaBridge.removePause();
      if (typeof ZaohuaBridge.removeResume === 'function') ZaohuaBridge.removeResume();
      ZaohuaBridge.removePause = null;
      ZaohuaBridge.removeResume = null;
      ZaohuaBridge.lifecyclePending = {};
      return;
    }
    ZaohuaBridge.requireCapability('game.lifecycle');
    ZaohuaBridge.registerOnlineLifecycle();
    ZaohuaBridge.report('lifecycle.registered', { paused: ZaohuaBridge.lifecyclePaused });
  },

  Zaohua_CompleteLifecycle__deps: ['$ZaohuaBridge'],
  Zaohua_CompleteLifecycle: function (requestPointer, paused, errorPointer) {
    var requestId = UTF8ToString(requestPointer);
    var pending = ZaohuaBridge.lifecyclePending[requestId];
    if (!pending) return;
    delete ZaohuaBridge.lifecyclePending[requestId];
    var error = errorPointer ? UTF8ToString(errorPointer) : '';
    if (error) {
      ZaohuaBridge.report('runtime.error', { message: error, source: 'lifecycle' });
      return;
    }
    ZaohuaBridge.lifecyclePaused = paused !== 0;
    if (pending.offline) {
      ZaohuaBridge.report(
        pending.paused ? 'lifecycle.pause.ack' : 'lifecycle.resume.ack',
        { paused: ZaohuaBridge.lifecyclePaused },
        requestId
      );
    }
  },

  Zaohua_Shutdown__deps: ['$ZaohuaBridge'],
  Zaohua_Shutdown: function () {
    ZaohuaBridge.shutdown();
  }
});
