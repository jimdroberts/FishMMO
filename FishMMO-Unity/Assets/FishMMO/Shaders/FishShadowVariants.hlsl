#ifndef FISHMMO_SHADOW_VARIANTS_INCLUDED
#define FISHMMO_SHADOW_VARIANTS_INCLUDED
// SampleShadowmap's uniform path handles hard/low/medium/high using each light's shadowParams.y.
// The supported clients use per-light quality; no separate filtering keyword programs are needed.
#define _SHADOWS_SOFT 1

// WebGPU: URP's lighting cbuffers kept out of the lit pipelines. URP's own switch (its GLES3 path): AdditionalLights,
// AdditionalLightShadows and urp_ReflectionProbeBuffer stop being cbuffers in the program (LightCookies stays one: URP declares
// it whatever the switch). Unity's WebGPU backend gives only the first maxDynamicUniformBuffersPerPipelineLayout (10) uniform
// bindings of a pipeline a dynamic offset; every later one is re-created as a dedicated buffer on each pass application, which
// cost the lit/vegetation forward pipelines (11-13 bindings) most of their CPU time. URP binds these as persistent constant
// buffers on WebGPU and never sets the plain globals the switch declares, so a WebGPU pass that lights with URP's additional
// lights, their shadows or the Forward+ probes must read them from the light table (FishLightCookieVariants.hlsl), which is
// gathered from those buffers. Every lit forward pass includes this file before URP's Core.hlsl
// (WebGpuRenderingCompatibilityTests).
#if defined(SHADER_API_WEBGPU) && !defined(LIGHT_SHADOWS_NO_CBUFFER)
#define LIGHT_SHADOWS_NO_CBUFFER
#endif
#endif
