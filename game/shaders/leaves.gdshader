shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx, depth_prepass_alpha;

// Leaf cards of trees and bushes. UV = place in the leaf atlas, UV2 = sway strength and shadow.
// INSTANCE_CUSTOM: x = shake or fallen (0..1), y = burnt, z = tint, w = random number
#include "res://shaders/shared.gdshaderinc"
//DEFINES
uniform sampler2D leaf_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 tint : source_color = vec3(1.0);
uniform float wind = 0.35;
uniform float mid_height = 4.0;
uniform float gone = 0.0; // metres from the camera at which grass has sunk into the meadow, 0 = never
uniform float ball = 0.25; // how much of the light falls as on one round ball instead of on every bough

varying vec4 inst;
varying vec2 fx;
varying float tone;
varying vec3 world;

void vertex() {
	inst = INSTANCE_CUSTOM;
	fx = vec2(UV2.x, UV2.y);
	tone = COLOR.r;
	vec3 round_normal = normalize(VERTEX - vec3(0.0, mid_height * 0.55, 0.0));
	NORMAL = normalize(mix(NORMAL, round_normal, ball));
	if (gone > 0.0) VERTEX *= 1.0 - smoothstep(gone * 0.55, gone, distance(MODEL_MATRIX[3].xyz, CAMERA_POSITION_WORLD));
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
#ifndef SIMPLE
	float t = TIME * (1.1 + wind * 1.6) + world.x * 0.11 + world.z * 0.07;
	vec2 sway = vec2(sin(t) + 0.5 * sin(t * 2.3 + inst.w * 6.0), cos(t * 0.8) * 0.6) * wind * 0.09 * UV2.x;
	vec2 flutter = vec2(sin(t * 5.1 + VERTEX.y * 3.0), cos(t * 4.3 + VERTEX.x * 4.0)) * wind * 0.035 * UV2.x;
	world.xz += sway * max(VERTEX.y, 0.0) * 0.35 + flutter;
	VERTEX = (inverse(MODEL_MATRIX) * vec4(world, 1.0)).xyz;
#endif
}

void fragment() {
	vec4 t = texture(leaf_tex, UV);
	// small copies of the picture lose their thin leaves, so crowns far away get some of them back
	vec2 px = UV * vec2(textureSize(leaf_tex, 0)), dx = dFdx(px), dy = dFdy(px);
	ALPHA = t.a * (1.0 + 0.24 * clamp(0.5 * log2(max(dot(dx, dx), dot(dy, dy))), 0.0, 5.0));
	ALPHA_SCISSOR_THRESHOLD = 0.42;
	vec3 c = t.rgb * tint * tone * mix(0.8, 1.2, inst.z);
	c = mix(c, vec3(dot(c, vec3(0.33))) * vec3(0.25, 0.2, 0.16), inst.y);
	vec3 up = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	c = mix(c, INK(vec3(0.80, 0.85, 0.92)), snow_on_things * smoothstep(0.1, 0.7, up.y) * 0.85);
	float s = seen(world.xz);
	c = veil(c, s);
	ALBEDO = c * mix(0.35, 1.0, fx.y) * s * cloud(world.xz, TIME) * (1.0 - wet * 0.2);
	ROUGHNESS = 0.72 - wet * 0.25;
	SPECULAR = 0.25 * s;
	if (!FRONT_FACING) NORMAL = -NORMAL; // the engine turns the light of the back around, leaves have none
	BACKLIGHT = c * 0.35 * s;
	AO = mix(0.4, 1.0, fx.y);
}
