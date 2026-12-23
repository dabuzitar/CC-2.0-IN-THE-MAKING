shader_type spatial;
render_mode unshaded, cull_back;

// The planet of the menu and of the match setup.
uniform sampler2D map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
// red + green: number of the country (0 = sea), blue: distance to the nearest border
uniform sampler2D ids : filter_nearest, repeat_enable;
uniform sampler2D lights : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail : filter_linear_mipmap, repeat_enable;
uniform vec3 sun = vec3(0.6, 0.4, 0.7);
uniform float clouds = 0.0;
uniform int me = 0;
uniform int foe = 0;
uniform int place = 0;
uniform int hover = 0;
uniform vec3 me_color : source_color = vec3(0.2, 0.55, 1.0);
uniform vec3 foe_color : source_color = vec3(1.0, 0.22, 0.15);
uniform vec2 size = vec2(4096.0, 2048.0);

varying vec3 at;

void vertex() { at = VERTEX; }

int id_at(vec2 uv) { vec3 c = textureLod(ids, uv, 0.0).rgb; return int(c.r * 255.0 + 0.5) + 256 * int(c.g * 255.0 + 0.5); }

// smooth edges although the numbers themselves cannot be mixed
float share(int want, vec2 uv) {
	vec2 p = uv * size - 0.5, f = fract(p);
	vec2 b = (floor(p) + 0.5) / size, s = 1.0 / size;
	float a = float(id_at(b) == want), c = float(id_at(b + vec2(s.x, 0.0)) == want), d = float(id_at(b + vec2(0.0, s.y)) == want), e = float(id_at(b + s) == want);
	return mix(mix(a, c, f.x), mix(d, e, f.x), f.y);
}

float edge(vec2 uv) {
	vec2 p = uv * size - 0.5, f = fract(p);
	vec2 b = (floor(p) + 0.5) / size, s = 1.0 / size;
	return mix(mix(textureLod(ids, b, 0.0).b, textureLod(ids, b + vec2(s.x, 0.0), 0.0).b, f.x), mix(textureLod(ids, b + vec2(0.0, s.y), 0.0).b, textureLod(ids, b + s, 0.0).b, f.x), f.y);
}

void fragment() {
	vec3 n = normalize(at);
	vec2 uv = vec2(atan(n.x, n.z) / TAU + 0.5, acos(clamp(n.y, -1.0, 1.0)) / PI);
	// without this, a thin seam appears where the map starts again
	vec2 dx = dFdx(uv), dy = dFdy(uv);
	if (abs(dx.x) > 0.5) dx.x = 0.0;
	if (abs(dy.x) > 0.5) dy.x = 0.0;
	vec4 ground = textureGrad(map, uv, dx, dy);
	float land = ground.a;
	vec3 view = normalize((INV_VIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz - (MODEL_MATRIX * vec4(at, 1.0)).xyz);
	vec3 wn = normalize((MODEL_MATRIX * vec4(n, 0.0)).xyz);
	float day = smoothstep(-0.25, 0.45, dot(wn, normalize(sun)));
	vec3 color = ground.rgb * mix(0.10, 1.12, day);
	// sun glitter on the sea
	vec3 h = normalize(normalize(sun) + view);
	color += vec3(0.62, 0.80, 1.0) * pow(max(dot(wn, h), 0.0), 26.0) * 0.20 * (1.0 - land) * day;
	// lights of the cities at night
	color += vec3(1.0, 0.70, 0.34) * textureGrad(lights, uv, dx, dy).r * (1.0 - smoothstep(0.0, 0.5, day)) * 1.5;

	float border = edge(uv);
	float line = (1.0 - smoothstep(0.0, 0.11, border)) * land;
	color = mix(color, vec3(0.02, 0.03, 0.045), line * 0.75);
	float shine = 0.5 + 0.5 * sin(TIME * 3.0);
	float rim = 1.0 - smoothstep(0.02, 0.42, border);
	if (me > 0) { float s = share(me, uv); color = mix(color, me_color * (0.42 + ground.g * 0.8) + me_color * rim * (0.7 + 0.35 * shine), s * 0.82); }
	if (foe > 0) { float s = share(foe, uv); color = mix(color, foe_color * (0.42 + ground.g * 0.8) + foe_color * rim * (0.7 + 0.35 * shine), s * 0.82); }
	if (place > 0) { float s = share(place, uv); color += vec3(1.0, 0.72, 0.2) * s * rim * (0.75 + 0.45 * shine); }
	if (hover > 0) { float s = share(hover, uv); color += vec3(0.55, 0.6, 0.65) * s * (0.16 + rim * 0.55); }

	// thin clouds, drifting slowly; the same picture is projected from three sides, so nothing is stretched
	if (clouds > 0.0) {
		vec3 w = pow(abs(n), vec3(4.0)); w /= w.x + w.y + w.z;
		vec2 go = vec2(TIME * 0.0012, 0.0);
		float big = texture(detail, n.zy * 0.42 + go).r * w.x + texture(detail, n.xz * 0.42 + go).r * w.y + texture(detail, n.xy * 0.42 + go).r * w.z;
		float fine = texture(detail, n.zy * 1.3 - go).g * w.x + texture(detail, n.xz * 1.3 - go).g * w.y + texture(detail, n.xy * 1.3 - go).g * w.z;
		float cloud = smoothstep(0.52, 0.86, big * 0.62 + fine * 0.42) * clouds;
		color = mix(color, vec3(0.90, 0.94, 1.0) * mix(0.04, 1.0, day), cloud);
	}

	float air = pow(1.0 - max(dot(wn, view), 0.0), 2.6);
	color = mix(color, vec3(0.16, 0.42, 0.85) * (0.25 + 0.95 * day), clamp(air * 0.95, 0.0, 1.0));
	ALBEDO = color;
}
