shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The battlefield: four natural grounds, paving and asphalt, blended by maps made in GroundMaps.cs.
#include "res://shaders/shared.gdshaderinc"
//DEFINES
uniform sampler2DArray ground_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray ground_nrm : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D splat : filter_linear, repeat_disable;    // dirt, rock, sand, paving
uniform sampler2D road_map : filter_linear, repeat_disable; // distance to the road edge; to the centre line; the same with a side (0.5 = on the line)
uniform sampler2DArray damage_map : filter_linear, repeat_disable; // tiles of 254 m: scorch, tracks, dug-up earth
uniform sampler2D damage_index : filter_nearest, repeat_disable, hint_default_black; // which picture a tile uses, 0 = none
uniform vec2 damage_tiles = vec2(1.0);
uniform vec3 tint : source_color = vec3(1.0);

// what grows here: red = tilled fields around the cities, green = woods
uniform sampler2D plant_map : filter_linear, repeat_disable, hint_default_black;
uniform vec3 wood_color : source_color = vec3(0.1, 0.16, 0.06);
uniform vec4 farm_color[4] : source_color;
uniform float farm_size = 120.0;    // metres along a field
uniform float farm_round = 0.0;     // 1 = round fields with a turning sprinkler, as in deserts
uniform float farm_strength = 0.0;

// circles painted on the ground: xy = centre, z = radius, w = width of the line (negative: filled)
const int MARKS = 10;
uniform vec4 marks[MARKS];
uniform vec4 mark_color[MARKS] : source_color;
uniform int mark_count = 0;
uniform vec4 strip;          // strike corridor: start xy, end xy
uniform vec4 strip_color : source_color = vec4(0.0);
uniform float strip_width = 12.0;
uniform vec4 grid;           // xy = centre, z = radius, w = strength

varying vec3 world;
varying vec3 wnormal;

// a picture that never seems to repeat: two shifted copies, exchanged for others from place to place
vec4 scattered(sampler2DArray t, vec2 uv, float layer, float place) {
#ifdef SIMPLE
	return texture(t, vec3(uv, layer));
#else
	float l = place * 9.0, i = floor(l), f = fract(l);
	vec2 dx = dFdx(uv), dy = dFdy(uv);
	vec4 one = textureGrad(t, vec3(uv + sin(vec2(3.0, 7.0) * i), layer), dx, dy);
	vec4 two = textureGrad(t, vec3(uv + sin(vec2(3.0, 7.0) * (i + 1.0)), layer), dx, dy);
	return mix(one, two, smoothstep(0.25, 0.75, f - 0.25 * (one.a - two.a)));
#endif
}

// A patchwork of crops with rows, hedges and tracks between them. rgb = colour, a = how much of it shows.
vec4 farmland(vec2 p, float fine, bool screen) {
	// every village has drawn its borders at another angle
	// the land of one village ends at a dirt track with hedges on both sides
	vec2 g = p / 560.0, home = floor(g);
	float d1 = 9.0, d2 = 9.0;
	for (int j = -1; j <= 1; j++)
	for (int i = -1; i <= 1; i++) {
		vec2 c = floor(g) + vec2(float(i), float(j));
		float d = distance(g, c + 0.15 + 0.7 * vec2(hash12(c + 0.5), hash12(c.yx + 7.3)));
		if (d < d1) { d2 = d1; d1 = d; home = c; }
		else d2 = min(d2, d);
	}
	float village = floor(hash12(home + 3.1) * 6.0), track = (d2 - d1) * 280.0;
	float turn = 0.35 + village * 0.9;
	mat2 way = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn)));
	vec2 q = way * p / farm_size;
	float row = floor(q.y);
	float narrow = farm_round > 0.5 ? 1.0 : mix(0.55, 1.5, hash12(vec2(row, village)));
	q.x = q.x * narrow + hash12(vec2(village, row)) * 7.0;
	vec2 cell = vec2(floor(q.x), row), f = fract(q);
	vec2 centre = (transpose(way) * vec2((cell.x + 0.5 - hash12(vec2(village, row)) * 7.0) / narrow, row + 0.5)) * farm_size;
	float id = hash12(cell + village * 17.0), id2 = hash12(cell.yx + village * 5.0 + 3.0);
	float here = smoothstep(0.35, 0.6, textureLod(plant_map, centre / map_size, 0.0).r) * step(id2, 0.93);
	vec2 rim = min(f, 1.0 - f) * vec2(farm_size / narrow, farm_size);
	float border = min(rim.x, rim.y), across = id > 0.5 ? f.y * farm_size : f.x * farm_size / narrow;
	if (farm_round > 0.5) {
		across = length(f - 0.5) * farm_size;
		border = 0.47 * farm_size - across;
		here *= step(id2, 0.62) * step(0.0, border);
	}
	vec3 c = farm_color[int(id * 3.99)].rgb * (0.82 + 0.36 * id2);
	// rows of plants close up, the lanes of the machines from higher up
	c *= 1.0 + 0.30 * fine * sin(across * 4.2) + 0.09 * step(0.9, fract(across / 14.0));
	vec3 hedge = mix(vec3(0.045, 0.075, 0.028), vec3(0.24, 0.19, 0.13), step(0.6, id2));
	c = mix(screen ? pow(hedge, vec3(0.4545)) : hedge, c, smoothstep(1.4, 2.6, min(border, track - 2.0)));
	vec3 mud = vec3(0.20, 0.155, 0.105);
	c = mix(screen ? pow(mud, vec3(0.4545)) : mud, c, smoothstep(1.7, 2.3, track));
	return vec4(c, here * farm_strength);
}

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnormal = NORMAL;
}

void fragment() {
	vec2 p = world.xz;
	vec2 m = 1.0 - abs(1.0 - mod(p / map_size, 2.0)); // behind the border the land goes on as a mirror image
	vec4 s = texture(splat, m);
	float away = length(VERTEX);
	float n1 = texture(cloud_map, p * 0.0041).r, n2 = texture(cloud_map, p * 0.037).g;
	// from far away the small spots would show as a grid; larger ones at another angle take their place
	n2 = mix(n2, texture(cloud_map, mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * p * 0.0067).b, smoothstep(220.0, 800.0, away) * 0.85);
	vec2 uv = p * 0.19;
	// steep faces are painted from the side
	vec3 an = abs(wnormal);
	vec2 wall = (an.x > an.z ? world.zy : world.xy) * 0.09;
	float steep = smoothstep(0.42, 0.68, 1.0 - an.y);

	// ragged edges instead of round patches
	float rag = (n2 - 0.5) * 0.55 + (texture(cloud_map, p * 0.11).b - 0.5) * 0.35;
	s.r = smoothstep(0.30, 0.62, s.r + rag * smoothstep(0.02, 0.3, s.r) * (1.0 - smoothstep(0.8, 1.0, s.r)));
	vec4 w = vec4(max(0.0, 1.0 - s.r - s.g - s.b), s.r, max(s.g, steep), s.b);
	vec4 a = texture(ground_tex, vec3(uv, 0.0));
	vec4 far = texture(ground_tex, vec3(uv.yx * 0.23 + 0.37, 0.0));
	// from high up the small pattern would repeat visibly, so larger ones take over
	float high = smoothstep(110.0, 560.0, away);
	vec4 wide = texture(ground_tex, vec3(vec2(uv.x + uv.y, uv.y - uv.x) * 0.075 + 0.11, 0.0));
	a = mix(a, mix(far, wide, 0.25 + 0.45 * high), 0.25 + 0.35 * n1 + 0.36 * high);
	float spot = mix(n1, n2, 0.22);
	vec4 b = mix(scattered(ground_tex, uv * 0.83 + 0.21, 1.0, spot), texture(ground_tex, vec3(uv.yx * 0.21 + 0.63, 1.0)), 0.18 + 0.42 * high);
	vec2 cu = mix(uv * 0.62, wall, step(0.3, steep));
	vec4 c = mix(texture(ground_tex, vec3(cu, 2.0)), texture(ground_tex, vec3(cu.yx * 0.27 + 0.4, 2.0)), 0.3 + 0.35 * n1);
	vec4 d = scattered(ground_tex, uv * 0.9 + 0.55, 3.0, spot);
	vec4 h = w * (0.25 + vec4(a.a, b.a, c.a, d.a)) ;
	h = max(h - (max(max(h.x, h.y), max(h.z, h.w)) - 0.16), 0.0) * step(0.004, w);
	h /= dot(h, vec4(1.0)) + 1e-5;
	vec3 color = a.rgb * h.x + b.rgb * h.y + c.rgb * h.z + d.rgb * h.w;
	float rough = 0.92;
	vec3 nm = vec3(0.0, 0.0, 1.0);
#ifndef SIMPLE
	vec4 na = texture(ground_nrm, vec3(uv, 0.0)) * h.x + texture(ground_nrm, vec3(uv * 0.83 + 0.21, 1.0)) * h.y + texture(ground_nrm, vec3(cu, 2.0)) * h.z + texture(ground_nrm, vec3(uv * 0.9 + 0.55, 3.0)) * h.w;
	nm.xy = na.xy * 2.0 - 1.0;
	rough = na.z;
	color *= mix(0.72, 1.0, na.a);
#endif
	if (farm_strength > 0.0) {
		vec4 farm = farmland(m * map_size, 1.0 - smoothstep(60.0, 260.0, away), OUTPUT_IS_SRGB);
		float free = farm.a * (1.0 - smoothstep(0.15, 0.4, max(s.g, s.b) + steep));
		color = mix(color, farm.rgb * (0.62 + 1.9 * dot(a.rgb, vec3(0.3, 0.5, 0.2))), free);
	}
	// trees far away and those behind the border are only painted
	float wood = texture(plant_map, m).g;
	vec2 past = max(max(-p, p - map_size), vec2(0.0));
	float only = max(smoothstep(900.0, 2200.0, away), smoothstep(0.0, 60.0, max(past.x, past.y)));
	float crowns = texture(cloud_map, mat2(vec2(0.28, 0.96), vec2(-0.96, 0.28)) * p * 0.0191).g;
	wood = smoothstep(0.10, 0.42, wood + (n2 - 0.5) * 0.30 + (crowns - 0.5) * 0.28);
	color = mix(color, wood_color * (0.62 + 0.75 * n2) * (0.7 + 0.6 * crowns), wood * mix(0.30, 0.92, only) * (1.0 - max(s.g, steep)));
	color *= tint * (0.86 + 0.26 * texture(cloud_map, p * 0.00087).r) * (0.80 + 0.42 * n1) * (0.86 + 0.28 * n2) * (0.88 + 0.24 * texture(cloud_map, p.yx * 0.0137).g);

	// pavements and roads
	float pave = smoothstep(0.42, 0.58, s.a + (n2 - 0.5) * 0.12);
	vec3 r = texture(road_map, m).rgb;
	float edge = (r.r - 0.5) * 16.0, centre = r.g < 0.16 ? (r.b - 0.5) * 16.0 : 8.0;
	float road = smoothstep(-0.18, 0.18, edge + (n2 - 0.5) * 0.35 * (1.0 - pave));
	if (pave + road > 0.001) {
		vec4 pv = texture(ground_tex, vec3(p * 0.17, 5.0));
		vec3 pc = pv.rgb * (0.7 + 0.35 * n1);
		color = mix(color, pc, pave);
		rough = mix(rough, 0.85, pave);
		// rolled asphalt: even, a little darker where the wheels run
		vec3 ac = mix(textureLod(ground_tex, vec3(p * 0.14, 4.0), 9.0).rgb, texture(ground_tex, vec3(p * 0.14, 4.0)).rgb, 0.30) * (0.93 + 0.14 * n1);
		ac *= 1.0 - 0.10 * smoothstep(1.1, 0.2, abs(abs(centre) - 1.9));
		float dash = step(0.45, fract((abs(p.x) + abs(p.y)) * 0.11));
		float blur = 0.5 * fwidth(edge);
		float line = (1.0 - smoothstep(0.09, 0.17 + blur, abs(centre))) * dash + (1.0 - pave) * (1.0 - smoothstep(0.07, 0.14 + blur, abs(edge - 1.25)));
		line *= 1.0 - smoothstep(0.3, 1.6, blur) * 0.7;
		ac = mix(ac, INK(vec3(0.55, 0.53, 0.46)), line * (0.45 + 0.5 * n2));
		ac = mix(ac, INK(vec3(0.42, 0.41, 0.39)), pave * (1.0 - smoothstep(0.1, 0.28, abs(edge - 0.12))));
		color = mix(color, ac, road);
		rough = mix(rough, 0.84, road);
		nm.xy *= 1.0 - max(pave, road) * 0.8;
	}

	// shore, wetness, snow
	float under = smoothstep(0.35, -0.5, world.y);
	color *= 1.0 - under * 0.5;
	rough = mix(rough, 0.35, under * step(-0.6, world.y));
	float puddle = wet * smoothstep(0.52, 0.72, n2 * 0.6 + n1 * 0.4 + (1.0 - h.x) * 0.12) * step(0.93, wnormal.y);
	color *= 1.0 - wet * 0.32;
	rough = mix(rough, 0.55, wet * 0.6);
	rough = mix(rough, 0.04, puddle);
	nm.xy *= 1.0 - puddle;
	float flake = snow_cover * smoothstep(0.35, 0.62, n2 * 0.5 + wnormal.y * 0.35 + snow_cover * 0.25 - road * (0.30 + 0.35 * n1) - h.y * 0.24);
	color = mix(color, (OUTPUT_IS_SRGB ? vec3(0.62, 0.68, 0.76) : vec3(0.80, 0.85, 0.92)) * (0.9 + 0.15 * n1), flake * step(0.05, world.y));
	rough = mix(rough, 0.7, flake);

	// war leaves traces
	vec2 tile = clamp(floor(p / 254.0), vec2(0.0), damage_tiles - 1.0);
	float layer = floor(texelFetch(damage_index, ivec2(tile), 0).r * 255.0 + 0.5);
	vec3 dm = texture(damage_map, vec3((clamp(p, vec2(0.0), map_size) - tile * 254.0 + 1.0) / 256.0, layer)).rgb * step(0.5, layer);
	// fresh earth from a crater
	float clod = smoothstep(0.1, 0.55, dm.b + (n2 - 0.5) * 0.5 * step(0.02, dm.b));
	vec3 dug = mix(INK(vec3(0.20, 0.145, 0.095)) * (0.8 + 0.5 * b.g), b.rgb * tint * 1.12, 0.72);
	color = mix(color, dug * (0.62 + 0.75 * n2), clod * 0.92);
	rough = mix(rough, 1.0, clod);
	float scorch = clamp(smoothstep(0.02, 0.66, dm.r + (n1 - 0.5) * 0.30 * smoothstep(0.0, 0.3, dm.r)) * (0.78 + 0.4 * n2), 0.0, 1.0);
	color = mix(color, INK(mix(vec3(0.105, 0.080, 0.058), vec3(0.030, 0.026, 0.023), smoothstep(0.45, 1.0, scorch))) * (0.7 + 0.6 * n2), scorch * 0.93);
	color *= 1.0 - dm.g * 0.35;
	rough = mix(rough, 1.0, scorch);

	float vis = seen(p);
	color = veil(color, vis);
	vec2 over = max(max(-p, p - map_size), vec2(0.0));
	// outside the area of operations the land is pale and dim
	float outside = smoothstep(0.0, 24.0, max(over.x, over.y));
	color = mix(color, vec3(dot(color, vec3(0.3, 0.5, 0.2))), outside * 0.55);
	vis *= 1.0 - outside * 0.5;
	color *= cloud(p, TIME) * vis;

	// painted marks: strike areas, ranges, building grid
	vec3 glow = vec3(0.0);
	for (int i = 0; i < mark_count; i++) {
		float dist = length(p - marks[i].xy);
		float thick = max(marks[i].w * 0.5, fwidth(dist) * 0.8);
		float k = marks[i].w > 0.0 ? 1.0 - smoothstep(thick, thick + fwidth(dist) * 1.3 + 0.05, abs(dist - marks[i].z)) : 0.0;
		k = max(k, step(dist, marks[i].z) * (marks[i].w > 0.0 ? 0.10 : 0.34));
		glow += mark_color[i].rgb * mark_color[i].a * k;
	}
	if (strip_color.a > 0.0 && distance(strip.xy, strip.zw) > 1.0) {
		vec2 ab = strip.zw - strip.xy;
		float len = max(length(ab), 0.01);
		vec2 dir = ab / len;
		float along = dot(p - strip.xy, dir), across = abs(dot(p - strip.xy, vec2(-dir.y, dir.x)));
		float in_len = step(-3.0, along) * step(along, len + 3.0);
		float body = in_len * step(across, strip_width);
		float rim = in_len * (1.0 - smoothstep(0.3, 0.9 + fwidth(across), abs(across - strip_width)));
		float arrow = step(0.72, fract(along * 0.045 - across * 0.03 - TIME * 1.3));
		glow += strip_color.rgb * (body * (0.10 + 0.22 * arrow) + rim * 0.9);
	}
	if (grid.w > 0.0) {
		vec2 g = abs(fract(p / 8.0 - 0.5) - 0.5) * 8.0;
		float line = 1.0 - smoothstep(0.06, 0.2 + fwidth(p.x), min(g.x, g.y));
		glow += vec3(0.35, 0.75, 1.0) * line * grid.w * (1.0 - smoothstep(grid.z * 0.4, grid.z, length(p - grid.xy)));
	}

	// moonlight: pale ground such as sand and snow loses most of its colour and brightness, dark meadows hardly change
	float pale = smoothstep(0.03, 0.26, dot(color, vec3(0.3, 0.5, 0.2))) * night;
	color = mix(color, mix(vec3(dot(color, vec3(0.3, 0.5, 0.2))), color, 0.45) * vec3(0.40, 0.43, 0.49), pale);
	ALBEDO = color;
	ROUGHNESS = rough;
	SPECULAR = mix(0.25, 0.5, puddle) * vis;
	EMISSION = glow;
#ifndef SIMPLE
	vec3 tang = normalize(vec3(1.0, 0.0, 0.0) - wnormal * wnormal.x);
	vec3 bitan = normalize(cross(wnormal, tang));
	vec3 bump = normalize(wnormal * max(0.3, sqrt(max(0.0, 1.0 - dot(nm.xy, nm.xy)))) + tang * nm.x + bitan * -nm.y);
	NORMAL = normalize((VIEW_MATRIX * vec4(bump, 0.0)).xyz);
#endif
}
