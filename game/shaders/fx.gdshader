shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

// Smoke, fire, sparks and flashes. Each copy hides its settings in the instance matrix (see Effects.cs):
//   column 0 = direction it is stretched along (0 = faces the camera)
//   column 1 = size, rotation (1000 = lies flat), image number
//   column 2 = colour
//   custom   = opacity, glow, additive share, age 0..1
//DEFINES
uniform sampler2D fire_tex : filter_linear_mipmap, repeat_disable;   // 6 x 6 frames: light from above, heat, light from the side, opacity
uniform sampler2D smoke_tex : filter_linear_mipmap, repeat_disable;  // 2 x 2 puffs, same channels
uniform sampler2D small_tex : filter_linear_mipmap, repeat_disable;  // 4 x 2 small shapes
#ifdef SOFT
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
#endif
uniform vec3 sun_color = vec3(1.0);
uniform vec3 sky_color = vec3(0.4, 0.5, 0.6);
uniform float sun_height = 0.8;

varying flat vec4 look;    // image, glow, additive, age
varying flat vec4 color;
varying vec2 uv2;

void vertex() {
	vec3 axis = MODEL_MATRIX[0].xyz, set = MODEL_MATRIX[1].xyz, pos = MODEL_MATRIX[3].xyz;
	color = vec4(pow(MODEL_MATRIX[2].xyz, vec3(2.2)), INSTANCE_CUSTOM.x);
	look = vec4(set.z, INSTANCE_CUSTOM.yzw);
	vec2 q = UV - 0.5;
	uv2 = vec2(UV.x, 1.0 - UV.y);
	vec3 world;
	float len = length(axis);
	if (len > 0.0001) {
		vec3 dir = axis / len;
		vec3 side = normalize(cross(dir, normalize(CAMERA_POSITION_WORLD - pos)));
		world = pos + dir * q.x * len + side * q.y * set.x;
	} else if (set.y > 900.0) {
		float r = set.y - 1000.0;
		vec2 t = vec2(q.x * cos(r) - q.y * sin(r), q.x * sin(r) + q.y * cos(r)) * set.x;
		world = pos + vec3(t.x, 0.0, t.y);
	} else {
		vec2 t = vec2(q.x * cos(set.y) - q.y * sin(set.y), q.x * sin(set.y) + q.y * cos(set.y)) * set.x;
		world = pos + INV_VIEW_MATRIX[0].xyz * t.x + INV_VIEW_MATRIX[1].xyz * t.y;
	}
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
}

vec4 tile(sampler2D tex, vec2 uv, float n, vec2 grid) {
	vec2 c = vec2(mod(n, grid.x), floor(n / grid.x));
	return texture(tex, (c + clamp(uv, 0.004, 0.996)) / grid);
}

void fragment() {
	float a = color.a;
#ifdef SOFT
	float d = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0);
	a *= clamp((VERTEX.z - v.z / v.w) * 0.55, 0.0, 1.0);
#endif
	vec3 c;
	float alpha;
	if (look.x < 5.0) {
		vec4 t;
		if (look.x < 0.5) {
			float f = look.w * 35.0;
			t = mix(tile(fire_tex, uv2, floor(f), vec2(6.0)), tile(fire_tex, uv2, min(35.0, floor(f) + 1.0), vec2(6.0)), fract(f));
			t.a *= 1.0 - smoothstep(0.30, 0.49, length(uv2 - 0.5)); // old puffs fill the tile: let them end softly
		} else t = tile(smoke_tex, uv2, look.x - 1.0, vec2(2.0));
		alpha = t.a * a;
		float lit = mix(0.35, 1.0, mix(t.b, t.r, sun_height));
		c = color.rgb * (sky_color * (0.45 + 0.55 * t.r) + sun_color * lit) * alpha;
		float h = look.x < 0.5 ? t.g : 0.0;
		c += (vec3(1.0, 0.30, 0.045) * pow(h, 1.4) + vec3(0.9, 0.62, 0.28) * pow(h, 4.0)) * look.y * alpha;
	} else {
		vec4 t = tile(small_tex, uv2, look.x - 10.0, vec2(4.0, 2.0));
		alpha = t.a * a;
		c = color.rgb * t.rgb * alpha * (look.y > 0.0 ? vec3(look.y) : sky_color * 0.8 + sun_color * 0.8);
	}
	ALBEDO = c;
	ALPHA = alpha * (1.0 - look.z);
}
