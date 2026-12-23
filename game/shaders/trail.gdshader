shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// Smoke ribbons behind rockets and missiles (see Ribbons.cs).
//   UV.x = across 0..1, UV.y = metres along the ribbon, UV2.x = age 0..1, UV2.y = random number of this ribbon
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
	float x = UV.x * 2.0 - 1.0, age = UV2.x;
	vec2 p = vec2(x * mix(1.1, 2.2, age), UV.y * mix(0.42, 0.24, age) + UV2.y * 50.0);
	float n = noise(p) * 0.62 + noise(p * 2.3 + 7.0) * 0.38;
	// the older the smoke, the more ragged its edge and the more holes
	float edge = 1.0 - smoothstep(mix(0.35, 0.05, age) + n * 0.45, 1.0, abs(x));
	float body = mix(1.0, smoothstep(0.18, 0.75, n), 0.35 + 0.65 * age);
	float light = 0.62 + 0.38 * smoothstep(-0.9, 0.7, -x + (n - 0.5));
	ALBEDO = SHINE(COLOR.rgb * (sky_color * 0.8 + sun_color * light));
	ALPHA = COLOR.a * edge * body;
}
