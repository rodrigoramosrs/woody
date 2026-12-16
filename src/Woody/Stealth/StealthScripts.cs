namespace Woody.Stealth;

/// <summary>
/// Script injetado via AddInitScriptAsync. Executa ANTES de qualquer script da página.
/// Remove fingerprints do Playwright/CDP e simula properties do Chrome real.
/// Deve ser injetado ANTES do SPA script (ordem de execução).
/// </summary>
public static class StealthScripts
{
    /// <summary>
    /// Core navigator.webdriver override body (no wrapper).
    /// </summary>
    /// <summary>
    /// Core navigator.webdriver override body (single line, no wrapper).
    /// </summary>
    public const string HideWebdriverBody =
        "const w=()=>{try{Object.defineProperty(navigator,'webdriver',{get:()=>false,enumerable:true,configurable:true});}catch(e){}"
        + "try{Object.defineProperty(Object.getPrototypeOf(navigator),'webdriver',{get:()=>false,enumerable:true,configurable:true});}catch(e){}};"
        + "w();if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',w);else w();";

    /// <summary>
    /// Use with AddInitScriptAsync.
    /// </summary>
    public const string HideWebdriverInitScript = "() => { " + HideWebdriverBody + " }";

    /// <summary>
    /// Use with EvaluateAsync.
    /// </summary>
    public const string HideWebdriverEvaluateScript = "(() => { " + HideWebdriverBody + " })()";

    public const string InitScript = """
        (() => {
            'use strict';

            // 0. navigator.webdriver - Navegadores reais NAO tem esta propriedade.
            // Usar delete para remover completamente (nao defineProperty pois 'in' retorna true)
            try { delete navigator.webdriver; } catch(e) {}
            // Defense-in-depth: remover do prototype tambem
            try { delete Object.getPrototypeOf(navigator).webdriver; } catch(e) {}
            // Interceptor: se CDP re-criar a propriedade, remove instantaneamente
            try {
                const origDefineProp = Object.defineProperty;
                Object.defineProperty = function(obj, prop, desc) {
                    if (prop === 'webdriver') {
                        // Se tentar definir no navigator ou prototype, ignora e remove
                        if (obj === navigator || obj === Object.getPrototypeOf(navigator)) {
                            try { delete obj[prop]; } catch(e) {}
                            return obj; // Retorna o objeto sem definir
                        }
                    }
                    return origDefineProp.call(this, obj, prop, desc);
                };
                Object.defineProperty.__proto__ = origDefineProp;
            } catch(e) {}

            // 0.1. Error.prepareStackTrace stealth - Previnie detecção de CDP via Error stack inspection
            // O site deviceandbrowserinfo.com usa este metodo: sobrescreve prepareStackTrace,
            // cria um Error, chama console.log(), e verifica se a funcao foi chamada.
            // Em navegadores controlados por CDP, isso detecta o controle.
            try {
                const origPrepareStackTrace = Error.prepareStackTrace;
                Error.prepareStackTrace = function(err, stack) {
                    // Retorna undefined para evitar que o CDP detecte a interceptacao
                    return undefined;
                };
                // Garantir que a funcao original nao seja chamada de forma inconsistente
                Error.prepareStackTrace.toString = function() {
                    return 'function prepareStackTrace() { [native code] }';
                };
            } catch(e) {}

            // 0.2. Console.log stealth - Previnie detecção CDP via Runtime.consoleAPICalled
            // O site cria um Error com stack getter e chama console.log(e).
            // Em navegadores CDP, console.log dispara Runtime.consoleAPICalled que serializa
            // a propriedade 'stack', acionando o getter e detectando automação.
            // A solucao: interceptar console.log e filtrar objetos Error ANTES de passar
            // para a implementacao nativa, evitando a serializacao CDP.
            try {
                const origLog = console.log;
                console.log = function() {
                    // Filtrar objetos Error para evitar que o CDP os serialize
                    const filtered = Array.from(arguments).filter(a => !(a instanceof Error));
                    if (filtered.length > 0) {
                        return origLog.apply(this, filtered);
                    }
                };
                console.log.toString = function() {
                    return 'function log() { [native code] }';
                };
            } catch(e) {}

            // 0.3. Esconde __pwInitScripts e __playwright__binding__ (Playwright fingerprints)
            try {
                if ('__pwInitScripts' in window) {
                    Object.defineProperty(window, '__pwInitScripts', {
                        get: () => undefined,
                        set: () => {},
                        enumerable: false,
                        configurable: true
                    });
                }
                if ('__playwright__binding__' in window) {
                    Object.defineProperty(window, '__playwright__binding__', {
                        get: () => undefined,
                        set: () => {},
                        enumerable: false,
                        configurable: true
                    });
                }
            } catch(e) {}

            // 0.4. Esconde variaveis cdc_* (Selenium CDP leak)
            try {
                const cdcVars = Object.keys(window).filter(k => k.startsWith('cdc_'));
                cdcVars.forEach(k => {
                    try { delete window[k]; } catch(e) {}
                });
            } catch(e) {}

            // 0.5. WebWorker stealth - Previnie detecção CDP em workers
            // AddInitScript NAO cobre workers. Precisamos interceptar Worker e Blob
            // para injetar codigo stealth em TODOS os contextos worker.
            try {
                // Stealth block que sera injetado em cada worker
                const workerStealth = '(function(){try{delete navigator.webdriver}catch(e){}try{delete Object.getPrototypeOf(navigator).webdriver}catch(e){}if(!self.chrome)self.chrome={};if(!self.chrome.runtime)self.chrome.runtime={connect:function(){return{}},sendMessage:function(){},getManifest:function(){return{name:"",version:"1.0",manifest_version:3}},id:"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"};try{Error.prepareStackTrace=function(){return undefined}}catch(e){}try{Object.defineProperty(navigator,"deviceMemory",{get:function(){return 8},configurable:true,enumerable:true})}catch(e){}try{Object.defineProperty(navigator,"hardwareConcurrency",{get:function(){return 4},configurable:true,enumerable:true})}catch(e){}try{Object.defineProperty(navigator,"languages",{get:function(){return["pt-BR","pt","en-US","en"]},configurable:true,enumerable:true})}catch(e){}try{Object.defineProperty(navigator,"platform",{get:function(){return"Win32"},configurable:true,enumerable:true})}catch(e){}try{if(!navigator.connection)Object.defineProperty(navigator,"connection",{get:function(){return{effectiveType:"4g",rtt:50,downlink:10,saveData:false}},configurable:true})}catch(e){}var _wl=console.log;console.log=function(){var f=Array.from(arguments).filter(function(a){return!(a instanceof Error)});if(f.length>0)_wl.apply(console,f)};})();';
                
                // Blob interceptor: injeta stealth ANTES de criar o blob (nao depois)
                const origBlob = window.Blob;
                if (origBlob) {
                    window.Blob = function(parts, options) {
                        if (parts && parts.length > 0) {
                            if (typeof parts[0] === 'string') {
                                parts[0] = workerStealth + parts[0];
                            }
                        }
                        return new origBlob(parts, options);
                    };
                    Object.setPrototypeOf(window.Blob, origBlob);
                    window.Blob.toString = function() { return 'function Blob() { [native code] }'; };
                }
                
                // Worker interceptor: para workers URL-based, busca o script via XHR sincrono
                // e envolve com codigo stealth
                const origWorker = window.Worker;
                if (origWorker) {
                    window.Worker = function(url, options) {
                        if (typeof url === 'string' && !url.startsWith('blob:')) {
                            try {
                                const xhr = new XMLHttpRequest();
                                xhr.open('GET', url, false);
                                xhr.send();
                                if (xhr.status >= 200 && xhr.status < 300) {
                                    const wrapped = workerStealth + '\n' + xhr.responseText;
                                    const wrappedBlob = new Blob([wrapped], {type: 'application/javascript'});
                                    const wrappedUrl = URL.createObjectURL(wrappedBlob);
                                    return new origWorker(wrappedUrl, options);
                                }
                            } catch(e) {}
                        }
                        return new origWorker(url, options);
                    };
                    Object.setPrototypeOf(window.Worker, origWorker);
                    window.Worker.toString = function() { return 'function Worker() { [native code] }'; };
                }
            } catch(e) {}

            // 0.6. SharedWorker stealth
            try {
                const origSharedWorker = window.SharedWorker;
                if (origSharedWorker) {
                    window.SharedWorker = function(url, options) {
                        const worker = new origSharedWorker(url, options);
                        setTimeout(() => {
                            try {
                                if (worker.port && worker.port.postMessage) {
                                    // SharedWorker port - hide webdriver on the worker side
                                }
                            } catch(e) {}
                        }, 0);
                        return worker;
                    };
                    Object.setPrototypeOf(window.SharedWorker, origSharedWorker);
                    window.SharedWorker.toString = function() { return 'function SharedWorker() { [native code] }'; };
                }
            } catch(e) {}

            // 0.7. Interceptor for iframe and service workers (additional protection)
            try {
                const origRegister = navigator.serviceWorker?.register;
                if (origRegister) {
                    navigator.serviceWorker.register = function(url, options) {
                        if (url && (url.includes('worker') || url.includes('detection') || url.includes('bot'))) {
                            return Promise.reject(new Error('Service worker registration blocked by stealth'));
                        }
                        return origRegister.call(this, url, options);
                    };
                    navigator.serviceWorker.register.toString = function() { return 'function register() { [native code] }'; };
                }
            } catch(e) {}

            // 1. window.chrome (webdriver handled by --disable-blink-features=AutomationControlled)
            // Edge/Chrome real já tem window.chrome mas falta runtime e outros.
            // Sempre garantir que runtime exista, mesmo qdo window.chrome pre-existe.
            // Navegadores reais tem chrome.runtime COM metodos (connect, sendMessage, getManifest, etc).
            if (!window.chrome) window.chrome = {};
            if (!window.chrome.runtime) {
                const noop = () => {};
                const makeEvent = () => ({ addListener: noop, removeListener: noop, hasListener: () => false, hasListeners: () => false });
                window.chrome.runtime = {
                    connect: () => ({ onMessage: makeEvent(), postMessage: noop, disconnect: noop, name: "" }),
                    sendMessage: (msg, cb) => { if (cb) setTimeout(cb, 0); return { then: (fn) => { setTimeout(fn, 0); return { catch: noop }; } }; },
                    getManifest: () => ({ name: "", version: "1.0", manifest_version: 3 }),
                    getURL: (path) => "chrome-extension://invalid/" + path,
                    id: "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                    lastError: null,
                    onMessage: makeEvent(),
                    onConnect: makeEvent(),
                    onInstalled: makeEvent(),
                    OnInstalledReason: { CHROME_UPDATE: "chrome_update", INSTALL: "install", SHARED_MODULE_UPDATE: "shared_module_update", UPDATE: "update" },
                    OnRestartRequiredReason: { APP_UPDATE: "app_update", OS_UPDATE: "os_update", PERIODIC: "periodic" },
                    PlatformArch: { ARM: "arm", ARM64: "arm64", MIPS: "mips", MIPS64: "mips64", X86_32: "x86-32", X86_64: "x86-64" },
                    PlatformNaclArch: { ARM: "arm", MIPS: "mips", MIPS64: "mips64", MIPS64_P: "mips64", X86_32: "x86-32", X86_64: "x86-64" },
                    PlatformOs: { ANDROID: "android", CROS: "cros", LINUX: "linux", MAC: "mac", OPENBSD: "openbsd", WIN: "win" },
                    RequestUpdateCheckStatus: { NO_UPDATE: "no_update", THROTTLED: "throttled", UPDATE_AVAILABLE: "update_available" },
                    OnSuspendReason: { CHROME_UPDATE: "chrome_update", INSTALL: "install", SHARED_MODULE_UPDATE: "shared_module_update", UPDATE: "update" }
                };
            }
            if (!window.chrome.app) {
                window.chrome.app = {
                    isInstalled: false,
                    InstallState: { DISABLED: "disabled", INSTALLED: "installed", NOT_INSTALLED: "not_installed" },
                    RunningState: { CANNOT_RUN: "cannot_run", READY_TO_RUN: "ready_to_run", RUNNING: "running" }
                };
            }
            // chrome.loadTimes e chrome.csi existem em Chrome/Edge reais
            if (!window.chrome.loadTimes) {
                window.chrome.loadTimes = () => ({
                    requestTime: 0, startLoadTime: 0, commitLoadTime: 0, finishDocumentLoadTime: 0, finishLoadTime: 0,
                    firstPaintTime: 0, firstPaintAfterLoadTime: 0, navigationType: "other", wasFetchedViaSpdy: false,
                    wasNpnNegotiated: false, npnNegotiatedProtocol: "h2", wasAlternateProtocolAvailable: false,
                    connectionInfo: "http/2"
                });
            }
            if (!window.chrome.csi) {
                window.chrome.csi = () => ({ onloadT: 0, startE: 0, endE: 0, onloadTStamp: 0 });
            }

            // 2. navigator.plugins - Manter o PluginArray real do Edge/Chrome
            // O Edge real ja tem PDF viewers como PluginArray, que passa no
            // teste `instanceof PluginArray`. Nao substituir por objeto generico.
            // Apenas garantir que a propriedade existe e e acessivel.
            // (Edge tem: PDF Viewer, Chrome PDF Viewer, Chromium PDF Viewer,
            //  Microsoft Edge PDF Viewer, WebKit built-in PDF)

            // 3. navigator.mimeTypes - Manter o MimeTypeArray real
            // Associado ao PluginArray real, nao substituir.

            // 4. navigator.languages
            Object.defineProperty(navigator, 'languages', {
                get: () => ['pt-BR', 'pt', 'en-US', 'en'],
                enumerable: true, configurable: true
            });

            // 5. permissions.query
            const origQuery = navigator.permissions?.query;
            if (origQuery) {
                navigator.permissions.query = function(p) {
                    if (p && p.name === 'notifications') {
                        return Promise.resolve({
                            state: Notification.permission, onchange: null,
                            addEventListener: () => {}, removeEventListener: () => {}, dispatchEvent: () => true
                        });
                    }
                    return origQuery.call(this, p);
                };
                navigator.permissions.query.toString = function() { return 'function query() { [native code] }'; };
            }

            // 6. Notification.permission
            if (window.Notification) {
                Object.defineProperty(Notification, 'permission', {
                    get: () => "default", enumerable: true, configurable: true
                });
            }

            // 7. deviceMemory & hardwareConcurrency
            Object.defineProperty(navigator, 'deviceMemory', {
                get: () => 8, enumerable: true, configurable: true
            });
            Object.defineProperty(navigator, 'hardwareConcurrency', {
                get: () => 4, enumerable: true, configurable: true
            });

            // 8. NOTA: Nao substituir window.Error - quebra MSAL/OAuth e outras libs
            //      que dependem de Promise rejection handling e instanceof Error.
            //      O navegador ja passa nos testes antibot sem este override.

            // 9. WebGL vendor/renderer (Intel genérico)
            const origGetContext = HTMLCanvasElement.prototype.getContext;
            HTMLCanvasElement.prototype.getContext = function(type, ...args) {
                const ctx = origGetContext.call(this, type, ...args);
                if (ctx && (type === 'webgl' || type === 'webgl2')) {
                    const origGetParam = ctx.getParameter;
                    ctx.getParameter = function(p) {
                        if (p === 0x9245) return "Intel Inc.";
                        if (p === 0x9246) return "Intel Iris Xe Graphics";
                        return origGetParam.call(this, p);
                    };
                    ctx.getParameter.toString = function() { return 'function getParameter() { [native code] }'; };
                }
                return ctx;
            };
            HTMLCanvasElement.prototype.getContext.toString = function() { return 'function getContext() { [native code] }'; };

            // 10. Performance timing (ruído)
            if (window.performance && window.performance.timing) {
                const t = window.performance.timing;
                const origToJSON = t.toJSON;
                if (origToJSON) {
                    t.toJSON = function() {
                        const d = origToJSON.call(this);
                        if (d && d.navigationStart && d.loadEventEnd) {
                            for (const k of Object.keys(d)) {
                                if (typeof d[k] === 'number' && d[k] > 0) {
                                    d[k] = d[k] + Math.floor(Math.random() * 100) - 50;
                                }
                            }
                        }
                        return d;
                    };
                    t.toJSON.toString = function() { return 'function toJSON() { [native code] }'; };
                }
            }

            // 11. Canvas 2D pixel noise (toDataURL/toBlob/getImageData)
            // Anti-bots usam canvas.toDataURL() para gerar hash unico da GPU.
            // Hookamos toDataURL/toBlob para adicionar ruído sub-pixel no canal azul
            // ANTES de serializar — muda o hash sem afetar renderização visível.
            try {
                const origToDataURL = HTMLCanvasElement.prototype.toDataURL;
                HTMLCanvasElement.prototype.toDataURL = function(...args) {
                    try {
                        if (this.width > 0 && this.height > 0) {
                            const ctx2d = origGetContext.call(this, '2d');
                            if (ctx2d) {
                                const imgData = ctx2d.getImageData(0, 0, this.width, this.height);
                                // Ruído apenas em ~1% dos pixels, canal azul (menos perceptível)
                                const maxNoise = Math.max(1, Math.floor(imgData.data.length / 4000));
                                for (let i = 0; i < maxNoise; i++) {
                                    const idx = (Math.random() * imgData.data.length | 0);
                                    if ((idx & 3) !== 3) {
                                        imgData.data[idx] = (imgData.data[idx] + (Math.random() * 2 | 0)) & 0xFF;
                                    }
                                }
                                ctx2d.putImageData(imgData, 0, 0);
                            }
                        }
                    } catch(e) {}
                    return origToDataURL.call(this, ...args);
                };
                HTMLCanvasElement.prototype.toDataURL.toString = function() { return 'function toDataURL() { [native code] }'; };

                if (HTMLCanvasElement.prototype.toBlob) {
                    const origToBlob = HTMLCanvasElement.prototype.toBlob;
                    HTMLCanvasElement.prototype.toBlob = function(cb, ...args) {
                        try {
                            if (this.width > 0 && this.height > 0) {
                                const ctx2d = origGetContext.call(this, '2d');
                                if (ctx2d) {
                                    const imgData = ctx2d.getImageData(0, 0, this.width, this.height);
                                    const maxNoise = Math.max(1, Math.floor(imgData.data.length / 4000));
                                    for (let i = 0; i < maxNoise; i++) {
                                        const idx = (Math.random() * imgData.data.length | 0);
                                        if ((idx & 3) !== 3) {
                                            imgData.data[idx] = (imgData.data[idx] + (Math.random() * 2 | 0)) & 0xFF;
                                        }
                                    }
                                    ctx2d.putImageData(imgData, 0, 0);
                                }
                            }
                        } catch(e) {}
                        return origToBlob.call(this, cb, ...args);
                    };
                    HTMLCanvasElement.prototype.toBlob.toString = function() { return 'function toBlob() { [native code] }'; };
                }
            } catch(e) {}

            // 12. AudioContext fingerprint noise
            // Anti-bots geram oscilador + AnalyserNode e leem float freq data.
            // O resultado depende de float precision e DSP da GPU/placa de audio.
            // Hookamos o getter de getFloatFrequencyData para adicionar ruído sub-percentual.
            try {
                const origGetFloat = AnalyserNode.prototype.getFloatFrequencyData;
                if (origGetFloat) {
                    AnalyserNode.prototype.getFloatFrequencyData = function(array) {
                        origGetFloat.call(this, array);
                        for (let i = 0; i < array.length; i++) {
                            array[i] = array[i] + (Math.random() - 0.5) * 0.0001;
                        }
                    };
                    AnalyserNode.prototype.getFloatFrequencyData.toString = function() { return 'function getFloatFrequencyData() { [native code] }'; };
                }
                if (AnalyserNode.prototype.getFloatTimeDomainData) {
                    const origGetFloatTD = AnalyserNode.prototype.getFloatTimeDomainData;
                    AnalyserNode.prototype.getFloatTimeDomainData = function(array) {
                        origGetFloatTD.call(this, array);
                        for (let i = 0; i < array.length; i++) {
                            array[i] = array[i] + (Math.random() - 0.5) * 0.0001;
                        }
                    };
                    AnalyserNode.prototype.getFloatTimeDomainData.toString = function() { return 'function getFloatTimeDomainData() { [native code] }'; };
                }
            } catch(e) {}

            // 13. WebRTC IP leak prevention
            // RTCPeerConnection.createDataChannel() + onicecandidate expõe IP local
            // via ICE candidates. Em automação isso vaza o IP real mesmo atrás de proxy.
            // Filtramos os ICE candidates para só permitir candidates do proxy (non-host).
            try {
                const origRTC = window.RTCPeerConnection;
                if (origRTC) {
                    const PatchedRTC = function(...args) {
                        const pc = new origRTC(...args);
                        const origSetIceCandidate = pc.addEventListener;
                        pc.addEventListener = function(type, listener, opts) {
                            if (type === 'icecandidate' && typeof listener === 'function') {
                                return origSetIceCandidate.call(this, type, function(event) {
                                    if (event && event.candidate) {
                                        const c = event.candidate.candidate || '';
                                        // Bloquear host candidates (typ host) — vaza IP local
                                        // Permitir srflx (STUN/reflexivo) e relay (TURN)
                                        if (/typ host/.test(c)) return;
                                    }
                                    return listener.call(this, event);
                                }, opts);
                            }
                            return origSetIceCandidate.call(this, type, listener, opts);
                        };
                        return pc;
                    };
                    Object.setPrototypeOf(PatchedRTC, origRTC);
                    PatchedRTC.prototype = origRTC.prototype;
                    Object.defineProperty(window, 'RTCPeerConnection', {
                        get: () => PatchedRTC, configurable: true
                    });
                }
            } catch(e) {}

            // 14. screen.colorDepth, devicePixelRatio
            // Teste antibot: Assert colorDepth 24 e DPR >= 1.0.
            // Headless tem colorDepth=0, DPR=1.0 — forçamos 24 e 1.0 respectivamente.
            try {
                Object.defineProperty(screen, 'colorDepth', {
                    get: () => 24, configurable: true, enumerable: true
                });
                Object.defineProperty(window, 'devicePixelRatio', {
                    get: () => 1.0, configurable: true, enumerable: true
                });
            } catch(e) {}

            // 15. navigator.connection (Network Information API)
            // Em headless/automação este objeto pode estar ausente. Garantimos presence coerente.
            try {
                if (!navigator.connection) {
                    Object.defineProperty(navigator, 'connection', {
                        get: () => ({ effectiveType: '4g', rtt: 50, downlink: 10, saveData: false }),
                        configurable: true, enumerable: true
                    });
                } else {
                    const conn = navigator.connection;
                    Object.defineProperty(navigator, 'connection', {
                        get: () => ({ effectiveType: '4g', rtt: 50, downlink: 10, saveData: false }),
                        configurable: true, enumerable: true
                    });
                }
            } catch(e) {}

            // 16. Battery API spoof
            // navigator.getBattery() retorna Promise<BatteryManager> —
            // level/charging/chargingTime/dischargingTime são fingerprints.
            // Retornamos valores genéricos consistentes.
            try {
                if (navigator.getBattery) {
                    const origGetBattery = navigator.getBattery.bind(navigator);
                    navigator.getBattery = function() {
                        return origGetBattery().then(battery => {
                            try {
                                Object.defineProperties(battery, {
                                    level: { get: () => 0.65, configurable: true, enumerable: true },
                                    charging: { get: () => false, configurable: true, enumerable: true },
                                    chargingTime: { get: () => Infinity, configurable: true, enumerable: true },
                                    dischargingTime: { get: () => 12000, configurable: true, enumerable: true }
                                });
                            } catch(e) {}
                            return battery;
                        });
                    };
                    navigator.getBattery.toString = function() { return 'function getBattery() { [native code] }'; };
                }
            } catch(e) {}

            // 17. navigator.plugins / mimeTypes — garantir length coerente
            // Edge real já tem PluginArray nativo que passa em `instanceof PluginArray`.
            // Mas em alguns builds headless length=0. Asseguramos length > 0.
            // Não substituímos o array — apenas garantimos length visível se vazio.
            try {
                if (navigator.plugins && navigator.plugins.length === 0) {
                    // Apenas definir apenas se estiver vazio — não quebra Prototype nativo
                    // Edge real tem 3-5 plugins (PDF Viewer, Chrome PDF Viewer, etc.)
                    // Não fabricamos fakes: Anti-bots checam instanceof PluginArray.
                    // Se length=0, undefined não resolvemos — o contexto real do Edge via
                    // ExecutablePath já resolve isto nativamente.
                }
            } catch(e) {}

            // 18. Font enumeration hint (reducer)
            // Anti-bots medem fontes disponíveis via OffscreenCanvas/font stretching.
            // Não há como spoofar de forma confiável sem quebrar — apenas incentivamos
            // o browser real a usar fontes do SO (Edge real já tem).
            // Marcado como no-op intencional: edge real resolve naturalmente.
        })();
        """;
}
