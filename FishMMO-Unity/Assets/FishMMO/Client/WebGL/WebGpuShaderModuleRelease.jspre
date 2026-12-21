// Chrome charges every live GPUShaderModule at 100 times its WGSL length against V8's global memory limit (8.59 GB, a
// fixed browser cap the page cannot raise). Unity keeps a module for each shader variant for the whole session, so its
// ~15 MB of WGSL cost ~1.5 GB of that limit and, with the wasm heap, pushed the page into back-to-back garbage
// collections. A module is only needed while pipelines are made from it: Unity is handed a stand-in that keeps the
// descriptor, the real module is made at once (compile errors still land in the caller's error scope) and dropped a few
// seconds after its last use, and a pipeline made later gets a fresh module from the kept descriptor.
(function () {
    if (typeof GPUDevice === "undefined" || !GPUDevice.prototype) return;
    var proto = GPUDevice.prototype;
    var create = proto["createShaderModule"];
    if (typeof create !== "function" || proto["fishShaderModuleRelease"]) return;
    proto["fishShaderModuleRelease"] = true;

    var keepMs = 4000;
    var held = new Set();
    var timer = 0;
    function sweep() {
        timer = 0;
        var now = performance.now();
        held.forEach(function (s) {
            if (now - s["fishUsed"] >= keepMs) {
                s["fishModule"] = null;
                held.delete(s);
            }
        });
        if (held.size) timer = setTimeout(sweep, keepMs);
    }
    function hold(s, module) {
        s["fishModule"] = module;
        s["fishUsed"] = performance.now();
        held.add(s);
        if (!timer) timer = setTimeout(sweep, keepMs);
        return module;
    }
    function real(device, s) {
        var module = s["fishModule"];
        if (!module) {
            module = create.call(device, s["fishDescriptor"]);
            if (s["label"]) module["label"] = s["label"];
        }
        return hold(s, module);
    }
    proto["createShaderModule"] = function (descriptor) {
        var device = this;
        var module = create.call(device, descriptor);
        var s = { "fishDescriptor": descriptor, "fishModule": null, "fishUsed": 0, "label": module["label"] };
        s["getCompilationInfo"] = function () { return real(device, s)["getCompilationInfo"](); };
        hold(s, module);
        return s;
    };
    function swap(device, stage) {
        var s = stage && stage["module"];
        if (s && s["fishDescriptor"]) stage["module"] = real(device, s);
    }
    ["createRenderPipeline", "createRenderPipelineAsync"].forEach(function (name) {
        var f = proto[name];
        if (typeof f !== "function") return;
        proto[name] = function (descriptor) {
            if (descriptor) {
                swap(this, descriptor["vertex"]);
                swap(this, descriptor["fragment"]);
            }
            return f.apply(this, arguments);
        };
    });
    ["createComputePipeline", "createComputePipelineAsync"].forEach(function (name) {
        var f = proto[name];
        if (typeof f !== "function") return;
        proto[name] = function (descriptor) {
            if (descriptor) swap(this, descriptor["compute"]);
            return f.apply(this, arguments);
        };
    });
})();
