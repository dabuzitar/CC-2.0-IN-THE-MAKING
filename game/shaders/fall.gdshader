shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

// Rain, snow and blowing sand: a box of small cards that wraps around the camera. No work for the processor.
uniform vec3 center;
uniform vec3 box = vec3(90.0, 60.0, 90.0);
uniform vec3 velocity = vec3(2.0, -46.0, 1.0);
uniform vec2 card = vec2(0.02, 0.9);
uniform vec4 color : source_color = vec4(0.8, 0.88, 1.0, 0.35);
uniform float wobble = 0.0;
varying float fade;

void vertex() {
	vec3 seed = VERTEX;             // random point in the unit cube
	vec2 corner = UV - 0.5;
	float speed = 0.8 + 0.4 * fract(seed.x * 17.0 + seed.z * 31.0);
	vec3 p = seed * box + velocity * speed * TIME;
	p.xz += vec2(sin(TIME * 1.7 + seed.y * 40.0), cos(TIME * 1.3 + seed.x * 40.0)) * wobble;
	p = mod(p - center + box * 0.5, box) - box * 0.5 + center;
	vec3 along = normalize(velocity);
	vec3 to_cam = normalize(CAMERA_POSITION_WORLD - p);
	vec3 side = normalize(cross(along, to_cam));
	if (wobble > 0.0) { side = INV_VIEW_MATRIX[0].xyz; along = INV_VIEW_MATRIX[1].xyz; }
	VERTEX = (inverse(MODEL_MATRIX) * vec4(p + side * corner.x * card.x + along * corner.y * card.y, 1.0)).xyz;
	float d = distance(CAMERA_POSITION_WORLD, p);
	fade = smoothstep(8.0, 26.0, d) * (1.0 - smoothstep(box.x * 0.38, box.x * 0.5, distance(p.xz, center.xz)));
}

void fragment() {
	vec2 q = UV - 0.5;
	float soft = wobble > 0.0 ? 1.0 - smoothstep(0.2, 0.5, length(q)) : 1.0 - smoothstep(0.25, 0.5, abs(q.y));
	ALBEDO = color.rgb;
	ALPHA = color.a * soft * fade;
}
