shader_type spatial;
render_mode blend_mix, depth_draw_opaque, diffuse_burley, specular_schlick_ggx, cull_back;

#include "res://shaders/shared.gdshaderinc"
//DEFINES
uniform sampler2D height_map : filter_linear, repeat_disable;
uniform sampler2D water_tex : filter_linear_mipmap, repeat_enable; // normal xy, height, detail
uniform vec3 deep : source_color = vec3(0.05, 0.2, 0.3);
uniform float chop = 0.5;
varying vec3 world;

vec2 pixel(vec2 at) { return (at / 4.0 + 0.5) / (map_size / 4.0 + 1.0); }

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 p = world.xz;
	vec2 inside = map_size * (1.0 - abs(1.0 - mod(p / map_size, 2.0))); // behind the border the land goes on as a mirror image
	float ground = texture(height_map, pixel(inside)).r;
	vec2 rim = clamp(p, vec2(0.0), map_size);
	float far = distance(p, rim);
	if (far > 0.0) { // and where the border lies in the water the open sea begins (the same rule as in GroundMesh.cs)
		float bend = sin(far / 260.0) * min(far * 0.22, 190.0);
		float border = texture(height_map, pixel(clamp(rim + bend, vec2(0.0), map_size))).r;
		ground = mix(ground, -16.0, clamp((1.5 - border) / 6.0, 0.0, 1.0) * clamp(far / 60.0, 0.0, 1.0));
	}
	float depth = max(0.0, world.y - ground);
	float t = TIME;
	vec4 a = texture(water_tex, p * 0.031 + t * vec2(0.011, 0.007));
	vec4 b = texture(water_tex, p * 0.074 - t * vec2(0.013, -0.010));
	vec2 n = (a.xy + b.xy - 1.0) * (0.28 + chop * 0.5);
#ifndef SIMPLE
	vec4 c = texture(water_tex, p * 0.21 + t * vec2(-0.021, 0.024));
	n += (c.xy - 0.5) * 0.35 * (0.5 + chop);
#else
	vec4 c = b;
#endif
	float k = 1.0 - exp(-depth * 0.62);
	vec3 shallow = mix(deep * 1.7 + vec3(0.02, 0.12, 0.11), deep, 0.25);
	vec3 col = mix(shallow, deep * 0.55, k);
	// currents and gusts give large waters a pattern
	col *= 0.86 + 0.28 * texture(cloud_map, p * 0.0011 + t * vec2(0.0006, 0.0003)).r;
	// surf rolls in along the shore
	float wave = sin(depth * 5.0 - t * 1.4 + a.z * 7.0) * 0.5 + 0.5;
	float foam = (1.0 - smoothstep(0.05, 0.85, depth)) * smoothstep(0.42, 0.75, wave * 0.55 + b.w * 0.6);
	foam += smoothstep(0.62, 0.95, a.z * b.z * 1.9 * (0.6 + 0.4 * c.w)) * 0.7 * smoothstep(0.55, 1.0, chop);
	foam = clamp(foam, 0.0, 1.0);
	col = mix(col, INK(vec3(0.78, 0.84, 0.86)), foam * 0.8 * (1.0 - 0.55 * night));
	vec2 over = max(max(-p, p - map_size), vec2(0.0));
	float s = seen(p);
	col = veil(col, s);
	float outside = smoothstep(0.0, 24.0, max(over.x, over.y));
	col = mix(col, vec3(dot(col, vec3(0.3, 0.5, 0.2))), outside * 0.4);
	s *= 1.0 - outside * 0.5;
	float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	ALBEDO = col * s * cloud(p, TIME);
	// from high up the small waves melt together: the sun is a broad glitter there and no mirror image
	float high = smoothstep(20.0, 620.0, length(VERTEX));
	ROUGHNESS = mix(mix(0.13, 0.58, sqrt(high)), 0.62, foam);
	SPECULAR = 0.42 * s * mix(1.0, 0.45 + 0.5 * texture(cloud_map, p * 0.0031 - t * vec2(0.0011, 0.0007)).r, high);
	METALLIC = 0.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(n.x, 1.0, n.y)), 0.0)).xyz);
	ALPHA = clamp(mix(0.25, 0.97, 1.0 - exp(-depth * 1.15)) + foam * 0.5 + fres * 0.3, 0.0, 1.0) * smoothstep(0.0, 0.10, depth);
}
