shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

// Smoke ribbons behind rockets and missiles (see Ribbons.cs).
//   VERTEX = point on the middle line, NORMAL = direction of the trail
//   UV.x = distance of this edge from the middle line, UV.y = length along the ribbon in widths, UV2.x = age 0..1, negative = vapour
//   UV2.y = 2 * random number + 0.25 + light of the engine on fresh smoke 0..1
#include "res://shaders/colour.gdshaderinc"
uniform vec3 sun_color = vec3(1.0);
uniform vec3 sky_color = vec3(0.4, 0.5, 0.6);

uniform sampler2D billows : repeat_enable, filter_linear_mipmap_anisotropic; // slope in red and green, height in blue

void vertex() {
	// turned towards whichever camera is looking
	vec3 side = cross(NORMAL, CAMERA_POSITION_WORLD - VERTEX);
	VERTEX += side / max(length(side), 1e-4) * UV.x;
	UV.x = step(0.0, UV.x);
}

void fragment() {
	float x = UV.x * 2.0 - 1.0, age = abs(UV2.x), seed = floor(UV2.y * 0.5), hot = clamp(UV2.y - seed * 2.0 - 0.25, 0.0, 1.0);
	// The pattern sticks to the smoke. It is measured in widths of the fresh trail in both directions, so billows are
	// as long as they are wide. The first factor is the growth of the ribbon as in Ribbons.Draw.
	vec2 q = vec2(x * 0.5 * (0.35 + 2.1 * sqrt(age)), UV.y) + seed * vec2(0.37, 0.73);
	// small billows melt into bigger ones
	vec3 m = mix(texture(billows, q * 0.24).rgb, texture(billows, q.yx * 0.105).grb, smoothstep(0.06, 0.55, age));
	// a trail that comes towards the eye is squeezed together: without this its pattern would turn into stripes
	m = mix(m, vec3(0.5, 0.5, 0.62), smoothstep(1.8, 5.0, fwidth(q.y) / max(fwidth(q.x), 1e-5)));
	vec2 slope = m.rg * 2.0 - 1.0;
	float n = m.b;
	// the outline follows the billows; the older the smoke, the softer and the more holes
	float rim = 0.40 + 0.60 * n, edge = 1.0 - smoothstep(rim - mix(0.12, 0.45, age), rim + mix(0.14, 0.32, age), abs(x));
	edge *= 1.0 - smoothstep(0.84, 1.0, abs(x));
	float body = mix(1.0, smoothstep(0.06, 0.55, n), 0.10 + 0.90 * age);
	// round like a tube and lit from above, every billow has its own bright and dark side
	vec3 across = (dFdx(VERTEX) * dFdy(UV.y) - dFdy(VERTEX) * dFdx(UV.y)) * sign(dFdx(UV.x) * dFdy(UV.y) - dFdy(UV.x) * dFdx(UV.y) + 1e-9);
	float up = dot(normalize(across + vec3(1e-6)), (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	float light = 0.36 + 0.42 * n + 0.22 * x * up + dot(slope, vec2(up, 0.5)) * mix(0.42, 0.24, age);
	ALBEDO = SHINE(COLOR.rgb * (sky_color * 0.8 + sun_color * clamp(light, 0.12, 1.05)) + vec3(2.6, 0.95, 0.25) * hot * hot * (1.0 - 0.6 * abs(x)));
	ALPHA = COLOR.a * edge * body;
	if (UV2.x < 0.0) {
		ALBEDO = SHINE(COLOR.rgb * (sky_color * 0.9 + sun_color * 0.62));
		ALPHA = COLOR.a * exp(-x * x * 5.0) * smoothstep(1.0, 0.8, abs(x));
	}
}
