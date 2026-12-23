shader_type spatial;
render_mode unshaded, cull_front, blend_add, depth_draw_never, shadows_disabled;

// Glow of the atmosphere around the planet.
uniform vec3 sun = vec3(0.6, 0.4, 0.7);
varying vec3 at;

void vertex() { at = (MODEL_MATRIX * vec4(normalize(VERTEX), 0.0)).xyz; }

void fragment() {
	vec3 centre = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz, eye = INV_VIEW_MATRIX[3].xyz;
	vec3 view = normalize(eye - centre), n = normalize(at);
	float side = dot(n, -view);
	float glow = pow(clamp(side * 2.35, 0.0, 1.0), 3.4);
	float day = smoothstep(-0.45, 0.6, dot(n, normalize(sun)));
	ALBEDO = vec3(0.16, 0.44, 1.0) * glow * (0.12 + 0.95 * day);
}
