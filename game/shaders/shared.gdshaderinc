#include "res://shaders/colour.gdshaderinc"
// Settings that every surface in the battle shares. Set from Materials.cs.
uniform sampler2D fog_map : repeat_disable, filter_linear, hint_default_white; // 0 never seen, 0.5 seen before, 1 in sight
uniform sampler2D cloud_map : repeat_enable, filter_linear_mipmap, hint_default_black;
uniform vec2 map_size = vec2(672.0);
uniform float fog_of_war = 0.0;   // 0 off, 1 on
uniform float satellite = 0.0;    // 0 normal view, 1 satellite picture
uniform float cloud_shadow = 0.0;
uniform float night = 0.0;        // 0 day, 1 night: lamps and windows
uniform float wet = 0.0;
uniform float snow_cover = 0.0; // fresh snow on the ground
uniform float snow_on_things = 0.0; // on roofs, trees and vehicles; in cold countries also below a clear sky

// How bright a place is for the player: a dark map picture where never explored, dimmed where not in sight.
// "screen" is true in the light renderer, which works with screen colours and would otherwise get too dark.
#define seen(p) seen_in(p, OUTPUT_IS_SRGB)
float seen_in(vec2 p, bool screen) {
	float f = texture(fog_map, p / map_size).r;
	float s = screen ? mix(0.50, 0.70, smoothstep(0.05, 0.45, f)) : mix(0.24, 0.50, smoothstep(0.05, 0.45, f));
	s = mix(s, 1.0, smoothstep(0.55, 0.95, f));
	return mix(1.0, mix(s, max(s, screen ? 0.78 : 0.62), satellite), fog_of_war);
}

// Places nobody has looked at yet have the cool colours of an old map picture. s = result of seen().
#define veil(c, s) veil_in(c, s, OUTPUT_IS_SRGB)
vec3 veil_in(vec3 c, float s, bool screen) {
	float k = 1.0 - (screen ? smoothstep(0.51, 0.66, s) : smoothstep(0.25, 0.44, s));
	return mix(c, vec3(dot(c, vec3(0.32, 0.54, 0.14))) * vec3(0.72, 0.98, 1.34), k * 0.74);
}

float cloud(vec2 p, float time) {
	float c = texture(cloud_map, p * 0.0008 + time * vec2(0.0032, 0.0011)).r * 0.65 + texture(cloud_map, p * 0.0022 - time * vec2(0.0012, 0.0026)).a * 0.35;
	return 1.0 - cloud_shadow * smoothstep(0.42, 0.66, c);
}

float hash12(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}
