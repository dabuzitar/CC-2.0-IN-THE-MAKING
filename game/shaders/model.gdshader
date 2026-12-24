shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_back;

// The one material used by all units and buildings. See pipeline/models/kit.py for what the vertex data means.
// INSTANCE_CUSTOM: x = player number + 16 * condition, y = damage 0..1, z = visible up to this height, w = random number
#include "res://shaders/shared.gdshaderinc"
//DEFINES

uniform vec3 team_color[10] : source_color;
uniform vec3 camo_a[10] : source_color;
uniform vec3 camo_b[10] : source_color;
uniform vec3 camo_c[10] : source_color;
uniform sampler2D camo_tex : repeat_enable, filter_linear_mipmap;
uniform sampler2D noise_tex : repeat_enable, filter_linear_mipmap;

#ifdef WALLS
#ifndef SIMPLE
#define SURFACES
uniform sampler2DArray surface_tex : repeat_enable, filter_linear_mipmap_anisotropic; // colour compared with its average, halved
uniform sampler2DArray surface_nrm : repeat_enable, filter_linear_mipmap; // direction of the surface, roughness, height
#endif
#endif

varying vec3 opos;
varying vec3 onorm;
varying vec4 paint;
varying vec4 surf;
varying flat vec4 inst;
varying vec3 world;

#ifndef SIMPLE
// 1 inside a narrow gap around whole numbers. Fades away before it could flicker.
float groove(float u, float half_width) {
	float w = fwidth(u);
	float d = abs(fract(u - 0.5) - 0.5);
	return (1.0 - smoothstep(half_width, half_width + w * 1.2 + 1e-4, d)) * clamp(1.4 - w * 2.4, 0.0, 1.0);
}
#endif

// 1 inside a rectangle with soft edges
float slot(vec2 p, vec2 lo, vec2 hi, vec2 w) {
	vec2 m = smoothstep(lo - w, lo + w, p) * (1.0 - smoothstep(hi - w, hi + w, p));
	return m.x * m.y;
}

void vertex() {
	opos = VERTEX;
	onorm = NORMAL;
	paint = vec4(OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2)), COLOR.a);
	surf = vec4(UV, UV2);
	inst = INSTANCE_CUSTOM;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	int code = int(inst.x + 0.5);
	int who = code & 15;
	int state = code >> 4;
#ifdef CLIP
	if (opos.y > inst.z) discard;
#endif
	vec3 an = abs(onorm);
	vec2 side = an.y > 0.6 ? opos.xz : (an.x > an.z ? opos.zy : opos.xy);
	vec3 base = paint.rgb;
	float metal = surf.x, rough = surf.y, glow = surf.z, ao = surf.w;
	float powered = state == 1 || state == 5 ? 0.0 : 1.0; // 5: the whole base has no electricity
	vec3 light = base * glow * (glow > 1.0 ? 1.0 : night) * powered;
	float kind = paint.a, solid = 1.0; // solid: 0 where a window is drawn
	vec2 tilt = vec2(0.0); // no two panes hang exactly alike
#ifdef WALLS
	if (glow > 0.45 && glow < 0.55 && rough < 0.13) { // window panes: at night some rooms are lit
		vec3 room = floor(opos / vec3(4.1, 3.0, 4.1) + 0.35);
		float r = hash12(room.xz * 1.7 + room.y * 5.3 + floor(inst.w * 60.0));
		light = vec3(1.0, 0.72, 0.38) * step(0.5, r) * (0.5 + 0.55 * fract(r * 7.0)) * night * powered;
	}
#endif

#ifdef WALLS
	// no two houses in a street were painted in the same year
	if ((kind > 0.167 && kind < 0.197) || (kind > 0.2335 && kind < 0.395))
		base *= mix(vec3(1.09, 1.0, 0.89), vec3(0.90, 0.97, 1.05), fract(inst.w * 7.31)) * (0.84 + 0.30 * fract(inst.w * 3.77));
#endif
	if (kind > 0.87) {
		base *= team_color[who];
	} else if (kind > 0.62 || (kind > 0.24 && kind < 0.37)) {
		// house fronts: one bay is 2.4 m wide, one floor 3.2 m high. The kinds are named in kit.py
		bool curtain = kind > 0.5;
		if (an.y < 0.6) {
			vec2 px = fwidth(side) + 0.002, w = px * 0.6; // metres per dot of the screen
			float fine = clamp(1.25 - px.y * 4.0, 0.0, 1.0); // thin lines vanish before they could flicker
			vec2 bay = vec2(curtain ? 1.2 : 2.4, 3.2), id = floor(side / bay);
			vec2 p = side - (id + vec2(0.5, 0.0)) * bay; // from the middle of the bay, above the floor
			vec2 room = floor(side / vec2(2.4, 3.2));
			float r = hash12(room + inst.w * 91.0 + float(who)), q = hash12(id * 1.7 + inst.w * 37.0);
			float lit = step(0.62, hash12(room * 1.3 + inst.w * 53.0)) * night * powered;
			vec3 lamp = mix(vec3(1.0, 0.72, 0.36), vec3(0.75, 0.88, 1.0), step(0.82, r)) * (0.5 + 0.7 * r);
			vec3 blind = INK(vec3(0.44, 0.42, 0.38)) * (0.65 + 0.5 * r);
			if (curtain) {
				bool fins = kind < 0.725, bands = kind > 0.775;
				// a closed strip hides the floor between two storeys
				float closed = 1.0 - smoothstep(-w.y, w.y, p.y - (bands ? 1.05 : 0.55));
				vec3 pane = base * (0.75 + 0.5 * r);
				// the sky shows in the glass, more of it higher up, where no other house stands in front
				pane += INK(vec3(0.13, 0.19, 0.25)) * (0.35 + 0.65 * smoothstep(4.0, 70.0, opos.y)) * (0.8 + 0.4 * q) * (1.0 - 0.9 * night);
				pane = mix(pane, blind, step(0.80, q) * smoothstep(-w.y, w.y, p.y - 1.4 - 1.5 * fract(q * 17.0)) * 0.42);
				float post = (1.0 - smoothstep(0.03, 0.03 + px.x * 1.3, 0.6 - abs(p.x))) * fine;
				vec3 strip = bands ? min(base * 2.2 + 0.10, vec3(0.8)) : base * 0.62;
				base = mix(pane, strip, closed);
				base = mix(base, fins ? vec3(0.55) : base * 0.5 + 0.03, post * (fins ? 0.9 : 0.8));
				base *= 1.0 - 0.35 * fine * (1.0 - closed) * smoothstep(2.9, 3.15, p.y);
				rough = mix(0.07, bands ? 0.6 : 0.25, closed);
				metal = mix(0.45, bands ? 0.0 : 0.4, closed);
				tilt = (vec2(q, r) - 0.5) * 0.022 * (1.0 - closed);
				solid = 0.0;
				light += (1.0 - closed) * lit * lamp;
			} else {
				bool old = kind > 0.265 && kind < 0.295, panel = kind > 0.325 && kind < 0.35, ribbon = kind > 0.35;
				vec2 hi = old ? vec2(0.55, 2.70) : panel ? vec2(0.88, 2.36) : ribbon ? vec2(1.26, 2.55) : vec2(0.68, 2.42);
				vec2 lo = vec2(-hi.x, old ? 0.72 : ribbon ? 1.0 : 0.92);
				float open = slot(p, lo, hi, w) * step(0.0, id.y);
				// stone around the opening, a sill that throws a shadow
				float around = clamp(slot(p, lo - vec2(0.17, 0.0), hi + vec2(0.17, 0.22), w) - open, 0.0, 1.0) * fine;
				base = mix(base, min(base * 1.2 + 0.09, vec3(0.85)), around * (old ? 0.85 : ribbon ? 0.0 : 0.22));
				float sill = slot(p, vec2(lo.x - 0.14, lo.y - 0.13), vec2(hi.x + 0.14, lo.y), w) * fine;
				base = mix(base, min(base * 1.25 + 0.06, vec3(0.85)), sill * 0.9);
				base *= 1.0 - 0.34 * fine * slot(p, vec2(lo.x - 0.10, lo.y - 0.36), vec2(hi.x + 0.10, lo.y - 0.13), w + 0.05);
				// old houses have a ledge between the floors, prefabricated ones a joint around every slab
				if (old) {
					base = mix(base, min(base * 1.2 + 0.07, vec3(0.85)), 0.8 * fine * slot(p, vec2(-9.0, -0.01), vec2(9.0, 0.14), w));
					base *= 1.0 - 0.30 * fine * smoothstep(3.0, 3.2, p.y);
				}
				if (panel) base *= 1.0 - 0.42 * fine * max(1.0 - smoothstep(0.02, 0.02 + px.y * 1.3, p.y), 1.0 - smoothstep(0.02, 0.02 + px.x * 1.3, 1.2 - abs(p.x)));
				// what can be seen in the opening: dark room, blind, white frame, shadow of the lintel
				vec3 pane = INK(vec3(0.018, 0.027, 0.036)) * (0.7 + 0.9 * r);
				float covered = step(0.50, q) * smoothstep(-w.y, w.y, p.y - mix(lo.y, hi.y, 0.15 + 0.8 * fract(q * 13.0)));
				pane = mix(pane, blind, covered);
				float bars = max(1.0 - smoothstep(0.025, 0.025 + px.x, abs(p.x)), 1.0 - smoothstep(0.05, 0.05 + px.x, min(hi.x - abs(p.x), min(p.y - lo.y, hi.y - p.y))));
				bars = max(bars, old ? 1.0 - smoothstep(0.025, 0.025 + px.y, abs(p.y - 2.05)) : 0.0) * fine;
				pane = mix(pane, INK(vec3(0.62, 0.61, 0.58)), bars * 0.85);
				pane *= 1.0 - 0.62 * smoothstep(hi.y - 0.42, hi.y - 0.20, p.y);
				pane *= 1.0 - 0.45 * smoothstep(hi.x - 0.24, hi.x - 0.12, p.x);
				base = mix(base, pane, open);
				float glassy = open * (1.0 - covered) * (1.0 - bars);
				rough = mix(rough, 0.08, glassy); metal = mix(metal, 0.5, glassy);
				tilt = (vec2(q, r) - 0.5) * 0.03 * glassy;
				solid = 1.0 - open;
				light += open * lit * lamp * mix(1.0, 0.5, covered);
			}
		} else if (curtain) base = INK(vec3(0.16));
	} else if (kind > 0.395) {
		vec3 c = camo_a[who];
#ifndef SIMPLE
		vec2 p = texture(camo_tex, side * 0.11 + inst.w).rg;
		c = mix(c, camo_b[who], p.r);
		c = mix(c, camo_c[who], p.g * (1.0 - p.r * 0.4));
#endif
#ifdef WALLS
		// buildings are lighter and warmer than vehicles and carry a breath of the national colour
		c = mix(mix(c, INK(vec3(0.50, 0.46, 0.39)), 0.46), team_color[who], 0.07) * 1.18;
#endif
#ifdef AIRCRAFT
		c = mix(vec3(dot(c, vec3(0.30, 0.45, 0.25))) * vec3(0.92, 1.0, 1.10) * 1.15 + vec3(0.02, 0.024, 0.03), c, 0.18);
#endif
		base *= c * 1.25;
	}

	float relief = 0.0; // height of the drawn detail in metres
	vec2 slope = vec2(0.0); // direction of a photographed surface
#ifdef SURFACES
	{ // the layers are named in Materials.cs, the numbers of the paints in kit.py
		bool floor_ = an.y > 0.6;
		float layer = -1.0, size = 4.5;
		if (kind > 0.02 && kind < 0.055) { layer = 4.0; size = 5.0; }
		else if ((kind > 0.055 && kind < 0.085) || (kind > 0.122 && kind < 0.137)) { layer = floor_ ? 1.0 : 0.0; size = floor_ ? 7.0 : 4.5; }
		else if (kind > 0.137 && kind < 0.152) { layer = 2.0; size = 2.4; }
		else if (kind > 0.152 && kind < 0.167) { layer = 3.0; size = 2.5; }
		else if (kind > 0.167 && kind < 0.182) { layer = 5.0; size = 1.9; }
		else if (kind > 0.182 && kind < 0.197) { layer = 6.0; size = 3.2; }
		else if (kind > 0.197 && kind < 0.209) { layer = 7.0; size = 2.2; }
		else if (kind > 0.209 && kind < 0.2155) { layer = 8.0; size = 4.0; }
		else if (kind > 0.2155 && kind < 0.2215) { layer = 9.0; size = 4.6; }
		else if (kind > 0.2215 && kind < 0.2275) { layer = 10.0; size = 0.8; }
		else if (kind > 0.2275 && kind < 0.2335) { layer = 11.0; size = 2.0; }
		else if (kind > 0.2335 && kind < 0.24) { layer = 12.0; size = 4.4; }
		else if (kind > 0.37 && kind < 0.395) { layer = 13.0; size = 3.2; }
		else if ((kind > 0.24 && kind < 0.295) || (kind > 0.35 && kind < 0.37)) { layer = 6.0; size = 3.2; }
		else if (kind > 0.295 && kind < 0.325) { layer = 5.0; size = 1.9; }
		else if (kind > 0.325 && kind < 0.35) { layer = 0.0; size = 4.5; }
		else if (kind > 0.40 && kind < 0.44) { layer = 8.0; size = 2.6; } // camouflage net
		if (layer > -0.5) {
			vec2 uv = vec2(side.x, -side.y) / size;
			// rows of tiles follow the slope of the roof, whichever way it falls
			if (layer > 11.5) uv = (an.x > an.z ? vec2(opos.z, opos.x * sign(onorm.x)) : vec2(opos.x, opos.z * sign(onorm.z))) / size;
			vec4 shape = texture(surface_nrm, vec3(uv, layer));
			// a much larger copy keeps the tile from showing and gives big surfaces their stains
			vec3 stains = texture(surface_tex, vec3(mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * side * 0.031 + inst.w, layer > 3.5 && layer < 6.5 ? 1.0 : layer)).rgb;
			vec3 look = texture(surface_tex, vec3(uv, layer)).rgb;
			if (kind > 0.395) look = stains = vec3(dot(look, vec3(0.3, 0.5, 0.2))); // nets keep the colours of the country
			base *= mix(vec3(1.0), look * 2.0 * mix(vec3(1.0), stains * 2.0, 0.5), solid);
			vec2 tip = shape.xy * 2.0 - 1.0;
			slope = -tip / sqrt(max(0.05, 1.0 - dot(tip, tip))) * solid;
			rough = clamp(rough + (shape.z - 0.5) * 0.7 * solid, 0.07, 1.0);
		}
	}
#endif
	slope += tilt;
#ifndef SIMPLE
	// surfaces that the shader draws: ribbed metal, concrete, riveted panels
	if (kind > 0.02 && kind < 0.055) {
		float u = an.y > 0.35 ? (an.z > an.x ? opos.x : opos.z) : side.x;
		float f = u * 2.7, fade = clamp(1.3 - fwidth(f) * 1.6, 0.0, 1.0);
		float wave = smoothstep(0.28, 0.62, abs(fract(f) - 0.5) * 2.0);
		relief = wave * 0.03 * fade;
		base *= mix(0.90, 0.76 + 0.24 * wave, fade);
		float sheet = hash12(vec2(floor(u / 1.1), floor((an.y > 0.35 ? (an.z > an.x ? opos.z : opos.x) : opos.y) / 5.0)) + floor(inst.w * 40.0));
		base *= 0.93 + 0.12 * sheet;
	} else if (kind > 0.055 && kind < 0.085) {
		vec2 cell = an.y > 0.6 ? side / 5.0 : side / vec2(3.4, 2.2);
		float line = max(groove(cell.x, 0.005), groove(cell.y, 0.007));
		base *= (0.92 + 0.14 * hash12(floor(cell) + floor(inst.w * 50.0))) * (1.0 - 0.45 * line);
		relief = -0.02 * line;
	} else if (kind > 0.085 && kind < 0.12) {
		float size = kind < 0.107 ? 0.95 : 2.8;
		vec2 q = side / size;
		float row = floor(q.y / 0.55 + 0.5), r = hash12(vec2(row, 3.7));
		vec2 cell = vec2(q.x / (0.8 + 0.9 * hash12(vec2(row, 7.1))) + r * 7.0, q.y / 0.55 + 0.5);
		float line = max(groove(cell.x, 0.010), groove(cell.y, 0.014));
		base *= (0.975 + 0.05 * hash12(floor(cell) + 0.5)) * (1.0 - (kind < 0.107 ? 0.15 : 0.20) * line);
		relief = -0.002 * size * line;
	}
#ifdef WALLS
	// rain draws dark streaks down the walls
	float drip = texture(noise_tex, vec2(side.x * 0.19 + inst.w, side.y * 0.013)).r * 0.7 + texture(noise_tex, vec2(side.x * 0.61, side.y * 0.04)).g * 0.3;
	base *= 1.0 - 0.26 * smoothstep(0.45, 0.85, drip) * (1.0 - smoothstep(0.3, 0.6, an.y)) * step(glow, 0.1);
#endif
	// dust near the ground and general wear
	float n = texture(noise_tex, side * 0.21 + inst.w * 3.0).g;
	float n2 = texture(noise_tex, side * 0.9).b;
	// large yards and runways are calmer, wet black surfaces are not spotted at all
	base *= mix(1.0, 0.80 + 0.40 * n, rough < 0.13 ? 0.0 : an.y > 0.9 && opos.y < 0.5 ? 0.42 : 1.0);
#ifndef AIRCRAFT
	base = mix(base, INK(vec3(0.19, 0.155, 0.11)), (1.0 - smoothstep(0.1, 1.5, opos.y)) * n * (an.y > 0.9 && opos.y < 0.5 ? 0.12 : 0.55) * step(0.13, rough) * step(0.1, kind + step(metal, 0.7)));
#endif
	rough = clamp(rough + (n2 - 0.5) * 0.22, 0.05, 1.0);
#else
	float n = 0.5, n2 = 0.5;
#endif
	// battle damage: soot, then glowing holes
	float hurt = inst.y;
	if (hurt > 0.02) {
#ifndef SIMPLE
		float patches = texture(noise_tex, side * 0.05 + inst.w * 5.0).r * 0.8 + n * 0.28;
#else
		float patches = 0.35 + 0.4 * hash12(floor(side * 0.35) + inst.w * 9.0);
#endif
		float burn = smoothstep(1.0 - hurt * 0.92, 1.42 - hurt * 0.92, patches);
		burn *= mix(1.0, 0.4, step(opos.y, 0.4) * step(0.7, an.y)); // yards stay cleaner than walls
		base = mix(base, base * 0.12 + INK(vec3(0.016, 0.014, 0.012)), burn * 0.93);
		rough = mix(rough, 0.95, burn); metal *= 1.0 - burn;
		light *= 1.0 - burn;
		light += vec3(1.0, 0.23, 0.03) * smoothstep(0.52, 0.9, hurt) * burn * smoothstep(0.62, 0.78, n2) * 1.6;
	}
	vec3 up = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	// snow lies in patches on flat parts; national colours stay readable, and engines keep vehicles nearly free of it
	float snow = snow_on_things * smoothstep(0.6, 0.92, up.y) * smoothstep(0.40, 0.72, n * 0.75 + n2 * 0.12 + snow_on_things * 0.22) * step(glow, 0.5) * (kind > 0.87 ? 0.10 : 1.0);
#ifdef WALLS
	// yards and runways are swept: only wide, thin drifts are left
	if (an.y > 0.9 && opos.y < 0.5) snow = snow_on_things * 0.8 * smoothstep(0.50, 0.72, texture(noise_tex, world.xz * 0.011).g * 0.8 + n * 0.2);
#else
	snow *= 0.5;
#endif
	// lawns, grass-covered bunkers and bushes disappear below the snow like the land around them
#ifdef WALLS
	float lawn = smoothstep(0.12, 0.42, up.y) * step(opos.y, 4.5);
#else
	float lawn = step(0.9, up.y) * step(opos.y, 0.6);
#endif
	snow = max(snow, snow_on_things * step(kind, 0.03) * lawn * smoothstep(1.07, 1.18, COLOR.g / max(max(COLOR.r, COLOR.b), 0.001)) * (0.80 + 0.2 * n));
	base = mix(base, OUTPUT_IS_SRGB ? vec3(0.66, 0.72, 0.80) : vec3(0.82, 0.87, 0.93), snow);
	rough = mix(rough, rough * 0.45, wet);
	base *= 1.0 - wet * 0.25;

	float rim = max(0.0, 1.0 - abs(dot(NORMAL, VIEW))); // a power of a negative number would flood the picture with white
	if (state == 1) { // switched off by an electronic attack: dark, and here and there an electric arc jumps over it
		float beat = floor(TIME * 8.0 + inst.w * 5.0);
		float thread = abs(texture(noise_tex, side * 0.055 + vec2(hash12(vec2(beat, 1.3)), hash12(vec2(beat, 7.9)))).r - 0.5);
		float place = smoothstep(0.60, 0.72, texture(noise_tex, side * 0.021 + vec2(hash12(vec2(beat, 3.1)), 0.4)).g);
		light = vec3(0.30, 0.62, 1.0) * (smoothstep(0.016, 0.0, thread) * 3.2 + smoothstep(0.10, 0.0, thread) * 0.30) * place;
		base *= 0.5;
	} else if (state == 2) { // stealth: only the owner sees it like this
		base = mix(base, INK(vec3(0.05, 0.16, 0.2)), 0.12);
		light += vec3(0.05, 0.42, 0.55) * pow(rim, 2.2) * 0.9;
	} else if (state == 3) { // extra armour
		light += vec3(0.15, 0.45, 0.9) * pow(rim, 3.0) * (0.6 + 0.3 * sin(TIME * 4.0 + opos.y));
	} else if (state == 6) { // the target of one of our strikes
		light += vec3(1.0, 0.13, 0.04) * (0.08 + pow(rim, 1.8) * (0.55 + 0.3 * sin(TIME * 5.0)));
	} else if (state == 7) { // enemies on the way to it
		light += vec3(1.0, 0.24, 0.05) * (0.03 + pow(rim, 2.6) * 0.42);
	} else if (state == 4) { // remembered or old satellite picture
		base = vec3(dot(base, vec3(0.5))) * vec3(0.86, 1.0, 1.14) + vec3(0.02, 0.026, 0.034); light = vec3(0.0); rough = 1.0; metal = 0.0;
	}
#ifdef CLIP
	light += vec3(1.0, 0.62, 0.22) * smoothstep(0.28, 0.0, inst.z - opos.y) * 1.4 * step(inst.z, 900.0) * step(0.45, opos.y);
#endif
#ifndef SIMPLE
	// the drawn detail catches the light
	{
		vec3 px = dFdx(VERTEX), py = dFdy(VERTEX), a = cross(py, NORMAL), b = cross(NORMAL, px);
		float det = dot(px, a);
		float hx = dFdx(relief) + dot(slope, dFdx(side)), hy = dFdy(relief) + dot(slope, dFdy(side));
		NORMAL = normalize(abs(det) * NORMAL - sign(det) * (hx * a + hy * b));
	}
#endif
	float s = seen(world.xz);
	base = veil(base, s);
	float shade = cloud(world.xz, TIME) * s;
	ALBEDO = base * mix(0.5, 1.0, ao) * shade;
	METALLIC = metal;
	ROUGHNESS = rough;
	SPECULAR = 0.45 * s;
	AO = ao;
	AO_LIGHT_AFFECT = 0.35;
	EMISSION = light * s;
}
