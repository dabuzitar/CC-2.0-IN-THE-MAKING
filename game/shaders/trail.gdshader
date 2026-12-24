shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// Smoke ribbons behind rockets and missiles (see Ribbons.cs).
//   UV.x = across 0..1, UV.y = length along the ribbon in widths, UV2.x = age 0..1
//   UV2.y = 2 * random number + 0.25 + light of the engine on fresh smoke 0..1
#include "res://shaders/colour.gdshaderinc"
uniform vec3 sun_color = vec3(1.0);
uniform vec3 sky_color = vec3(0.4, 0.5, 0.6);

float hash(vec2 p) { return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); }

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	float x = UV.x * 2.0 - 1.0, age = UV2.x, seed = floor(UV2.y * 0.5), hot = clamp(UV2.y - seed * 2.0 - 0.25, 0.0, 1.0);
	vec2 p = vec2(x * mix(1.0, 1.9, age), UV.y * mix(0.34, 0.20, age) + seed * 7.0);
	float a = noise(p), b = noise(p * 2.3 + 7.0), c = noise(p * 5.3 + 3.0), n = a * 0.56 + b * 0.30 + c * 0.14;
	// the older the smoke, the more ragged its edge and the more holes
	float edge = 1.0 - smoothstep(mix(0.42, 0.08, age) + n * 0.50, 1.0, abs(x));
	float body = mix(1.0, smoothstep(0.20, 0.72, n), 0.25 + 0.75 * age);
	// round like a tube, bright where it faces the sky, with darker folds between the billows
	vec3 side = normalize(dFdx(VERTEX) * dFdy(UV.x) - dFdy(VERTEX) * dFdx(UV.x) + vec3(1e-6)) * sign(dFdx(UV.x) * dFdy(UV.y) - dFdy(UV.x) * dFdx(UV.y) + 1e-9);
	float up = abs(dot(side, (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz));
	float fold = (noise(p + vec2(0.16, 0.13)) - a) + (noise(p * 2.3 + vec2(7.22, 7.18)) - b) * 0.6;
	float light = 0.60 + 0.24 * (1.0 - abs(x)) + 0.16 * up * sign(x) + 0.75 * fold;
	ALBEDO = SHINE(COLOR.rgb * (sky_color * 0.8 + sun_color * clamp(light, 0.25, 1.15)) + vec3(2.6, 0.95, 0.25) * hot * hot * (1.0 - 0.6 * abs(x)));
	ALPHA = COLOR.a * edge * body;
}
