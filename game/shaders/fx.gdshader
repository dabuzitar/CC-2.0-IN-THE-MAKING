shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// Smoke, fire, sparks and flashes. Each copy hides its settings in the instance matrix (see Effects.cs):
//   column 0 = direction it is stretched along (0 = faces the camera)
//   column 1 = size, rotation (1000 = lies flat), image number
//   column 2 = colour
//   custom   = opacity, glow, additive share, age or moment of the film 0..1
// Image numbers: 0-15 single clouds, 20-27 small shapes, from 40 films of simulated explosions.
#include "res://shaders/colour.gdshaderinc"
//DEFINES
uniform sampler2DArray sheet_tex : filter_linear_mipmap, repeat_disable; // 8 x 8 pictures: light from above, heat, light from the left, opacity
uniform sampler2DArray flow_tex : filter_linear, repeat_disable;         // movement of every spot until the next picture
uniform vec3 sheet_info[12];                                             // foot point, strength of the movement, repeats
uniform sampler2D smoke_tex : filter_linear_mipmap, repeat_disable;      // 4 x 4 clouds, same channels
uniform sampler2D small_tex : filter_linear_mipmap, repeat_disable;      // 4 x 2 small shapes
#ifdef SOFT
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
#endif
uniform vec3 sun_color = vec3(1.0);
uniform vec3 sky_color = vec3(0.4, 0.5, 0.6);
uniform float sun_height = 0.8;
uniform float mirrored = 0.0;

varying flat vec4 look;    // image, glow, additive, age
varying flat vec4 color;
varying flat float hard;   // 1 / metres over which it fades out in front of solid things
varying vec2 uv2;

void vertex() {
	vec3 axis = MODEL_MATRIX[0].xyz, set = MODEL_MATRIX[1].xyz, pos = MODEL_MATRIX[3].xyz;
	color = vec4(pow(MODEL_MATRIX[2].xyz, vec3(2.2)), INSTANCE_CUSTOM.x);
	look = vec4(set.z, INSTANCE_CUSTOM.yzw);
	vec2 q = UV - 0.5;
	uv2 = vec2(UV.x, 1.0 - UV.y);
	vec3 world;
	float len = length(axis), pull = 0.0;
	hard = 0.55;
	if (len > 0.0001) {
		vec3 dir = axis / len;
		vec3 side = normalize(cross(dir, normalize(CAMERA_POSITION_WORLD - pos)));
		world = pos + dir * q.x * len + side * q.y * set.x;
	} else if (set.y > 900.0) {
		float r = set.y - 1000.0;
		vec2 t = vec2(q.x * cos(r) - q.y * sin(r), q.x * sin(r) + q.y * cos(r)) * set.x;
		world = pos + vec3(t.x, 0.0, t.y);
	} else {
		if (set.z > 39.0) {
			// a film stands with its foot on the ground; seen from straight above its middle lies there
			q.y += (0.5 - sheet_info[int(set.z + 0.5) - 40].x) * clamp(INV_VIEW_MATRIX[1].y * 1.35, 0.0, 1.1);
			pull = set.x * 0.36;
			hard = 1.0 / max(1.8, set.x * 0.05);
		} else if (set.z > 19.0 && set.z < 22.0) {
			// light shines over the ground, which must not cut it off in a line
			pull = set.x * 0.4;
			hard = 1.0 / max(1.8, set.x * 0.3);
		}
#ifndef SOFT
		// without soft edges the ground would cut single clouds off in a straight line
		else if (set.z < 16.0) pull = set.x * 0.34;
#endif
		if (set.z < 16.0 || set.z > 39.0) uv2.x = mix(uv2.x, 1.0 - uv2.x, mirrored);
		vec2 t = vec2(q.x * cos(set.y) - q.y * sin(set.y), q.x * sin(set.y) + q.y * cos(set.y)) * set.x;
		world = pos + INV_VIEW_MATRIX[0].xyz * t.x + INV_VIEW_MATRIX[1].xyz * t.y;
	}
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	// films come a little towards the camera, so that their lower half is not hidden by the ground they stand on
	VERTEX *= 1.0 - min(pull / max(length(VERTEX), 0.1), 0.5);
}

vec4 tile(sampler2D tex, vec2 uv, float n, vec2 grid) {
	vec2 c = vec2(mod(n, grid.x), floor(n / grid.x));
	return texture(tex, (c + clamp(uv, 0.004, 0.996)) / grid);
}

vec4 film(vec2 uv, float layer, float moment) {
	vec3 info = sheet_info[int(layer + 0.5)];
	float f = moment * (info.z > 0.5 ? 64.0 : 63.0), i = floor(f), t = f - i, j = info.z > 0.5 ? mod(i + 1.0, 64.0) : min(i + 1.0, 63.0);
	vec2 a = vec2(mod(i, 8.0), floor(i / 8.0)), b = vec2(mod(j, 8.0), floor(j / 8.0));
	uv = clamp(uv, 0.003, 0.997);
#ifdef FLOW
	// both pictures are bent towards the moment between them, so that slow motion does not flicker
	vec2 v = (textureLod(flow_tex, vec3((a + clamp(uv, 0.01, 0.99)) / 8.0, layer), 0.0).rg - 0.5) * 2.0 * info.y;
	return mix(texture(sheet_tex, vec3((a + clamp(uv - v * t, 0.003, 0.997)) / 8.0, layer)), texture(sheet_tex, vec3((b + clamp(uv + v * (1.0 - t), 0.003, 0.997)) / 8.0, layer)), t);
#else
	return mix(texture(sheet_tex, vec3((a + uv) / 8.0, layer)), texture(sheet_tex, vec3((b + uv) / 8.0, layer)), t);
#endif
}

void fragment() {
	float a = color.a;
#ifdef SOFT
	float d = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0);
	a *= clamp((VERTEX.z - v.z / v.w) * hard, 0.0, 1.0);
#endif
	vec3 c;
	float alpha;
	if (look.x < 16.0 || look.x > 39.0) {
		vec4 t = look.x > 39.0 ? film(uv2, look.x - 40.0, look.w) : tile(smoke_tex, uv2, look.x, vec2(4.0));
		// clouds that reach the edge of their picture fade out there instead of ending in a straight line
		// the fade follows the billows and is widest in the corners, so that no box shows
		float side = min(uv2.x, 1.0 - uv2.x), corner = abs(uv2.y - 0.5) * 2.0;
		alpha = t.a * a * smoothstep(0.0, mix(0.13, 0.34, corner * corner * corner), side * (0.55 + 0.9 * t.r)) * smoothstep(0.0, 0.07, uv2.y) * smoothstep(0.0, 0.03, 1.0 - uv2.y);
		float above = t.r * t.r, lit = mix(t.b * t.b, above, sun_height), h = t.g;
		c = color.rgb * (sky_color * (0.30 + 0.70 * above) + sun_color * (0.05 + 1.15 * lit)) * alpha;
		if (OUTPUT_IS_SRGB) {
			// without the glow around bright things fire would only look white, so it is painted in its colours
			c = SHINE(c / max(alpha, 0.001)) * alpha;
			vec3 hot = mix(vec3(0.80, 0.20, 0.03), mix(vec3(1.0, 0.55, 0.12), vec3(1.0, 0.90, 0.55), smoothstep(0.65, 1.0, h)), smoothstep(0.15, 0.7, h));
			c = mix(c, hot * alpha, smoothstep(0.04, 0.35, h) * min(look.y, 1.0));
		} else {
			// cooling gas glows dark red, then orange; only the hottest folds are nearly white
			c += (vec3(0.95, 0.12, 0.012) * h * h * 0.55 + vec3(1.0, 0.36, 0.05) * pow(h, 3.5) + vec3(0.9, 0.66, 0.30) * pow(h, 9.0) * 1.5) * look.y * alpha;
		}
	} else {
		vec4 t = tile(small_tex, uv2, look.x - 20.0, vec2(4.0, 2.0));
		alpha = t.a * a;
		c = color.rgb * t.rgb * alpha * (look.y > 0.0 ? vec3(look.y) : sky_color * 0.8 + sun_color * 0.8);
		if (OUTPUT_IS_SRGB) c = SHINE(c / max(alpha, 0.001)) * alpha;
	}
	ALBEDO = c;
	ALPHA = alpha * (1.0 - look.z);
}
