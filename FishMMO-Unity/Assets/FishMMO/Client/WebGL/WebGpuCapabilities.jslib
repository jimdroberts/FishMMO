mergeInto(LibraryManager.library, {
    // The GPUDevice Unity created. Unity's WebGPU setup publishes it as Module["WebGPU"].device: the device object itself
    // on older players, and on newer ones the id the player's WebGPU bindings keep it under in their object table (wgpu).
    // Null when neither gives a device.
    $FishMMOWebGpuDevice: function () {
        var api = Module["WebGPU"];
        var device = api && api["device"];
        if (device && typeof device === "object" && device.features) return device;
        if (device !== undefined && device !== null && typeof wgpu !== "undefined") {
            var resolved = wgpu[typeof device === "bigint" ? Number(device) : device];
            if (resolved && resolved.features) return resolved;
        }
        return null;
    },

    // Adapter support is insufficient: the feature must be enabled on the device Unity created. Never throws: an
    // exception here would reach the player's error handler and stop the game.
    FishMMOWebGpuHasIndirectFirstInstance__deps: ['$FishMMOWebGpuDevice'],
    FishMMOWebGpuHasIndirectFirstInstance__sig: 'i',
    FishMMOWebGpuHasIndirectFirstInstance: function () {
        try {
            var device = FishMMOWebGpuDevice();
            return device && device.features.has("indirect-first-instance") ? 1 : 0;
        } catch (e) {
            return 0;
        }
    },

    // One line describing Unity's actual WebGPU device: its enabled features (texture-compression-bc decides whether
    // DXT/BC textures stay compressed on the GPU or are expanded) and the limits that bound GPU memory use. The string
    // is malloc'd; IL2CPP frees a returned string itself. 'p' return: a pointer under Wasm64.
    FishMMOWebGpuDescribe__deps: ['$FishMMOWebGpuDevice', '$lengthBytesUTF8', '$stringToUTF8', 'malloc'],
    FishMMOWebGpuDescribe__sig: 'p',
    FishMMOWebGpuDescribe: function () {
        var text;
        try {
            var device = FishMMOWebGpuDevice();
            if (!device) {
                text = "no WebGPU device";
            } else {
                var features = [];
                device.features.forEach(function (f) { features.push(f); });
                features.sort();
                var l = device.limits;
                text = "features [" + features.join(", ") + "]; limits maxTextureDimension2D " + l.maxTextureDimension2D
                    + ", maxTextureArrayLayers " + l.maxTextureArrayLayers + ", maxBufferSize " + l.maxBufferSize
                    + ", maxStorageBufferBindingSize " + l.maxStorageBufferBindingSize;
                var info = device.adapterInfo;
                if (info) text += "; adapter " + [info.vendor, info.architecture, info.device, info.description].filter(Boolean).join(" / ");
            }
        } catch (e) {
            text = "WebGPU device not readable: " + e;
        }
        var size = lengthBytesUTF8(text) + 1;
        var ptr = _malloc(size);
        stringToUTF8(text, ptr, size);
        return ptr;
    }
});
