shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

// Water that condenses in the low pressure around a fast aircraft (meshes: UnitRenderer.Air.cs).
//   UV2.y = 0: bells inside each other, UV.x once around, UV.y = 0 at the front, 1 at the rear edge, where the shock wave ends the cloud
//           1: the disc that closes them, UV.y = 0 in the middle, 1 at the rim
//           2: mist over a wing in a hard turn, UV.x = 0 at the fuselage, 1 at the tip, UV.y = 0 at the front edge
//   UV2.x = number of the layer, custom = strength, random number
#include "res://shaders/colour.gdshaderinc"
uniform sampler2D noise_tex : repeat_enable, filter_linear_mipmap;
uniform vec3 light = vec3(1.0);
varying flat vec2 look;
varying flat vec2 layer;
varying flat vec3 forward;

void vertex() {
	look = INSTANCE_CUSTOM.xy;
	layer = UV2;
	forward = normalize(MODELVIEW_MATRIX[0].xyz);
}

void fragment() {
	// threads that run backwards and flicker with the wake
	float t = TIME * 3.1 + look.y * 7.0 + layer.x * 0.37;
	float threads = texture(noise_tex, vec2(UV.x * 5.0 + layer.x * 0.21, UV.y * 0.22 - t)).r;
	float flakes = texture(noise_tex, vec2(UV.x * 2.0 + layer.x * 0.43, UV.y * 0.8 - t * 1.6)).g;
	float n = threads * 0.62 + flakes * 0.38, a;
	if (layer.y < 0.5) {
		// ragged where the cloud begins, cut off sharply where it ends; thin where one looks along the edge of a bell
		float facing = abs(dot(normalize(NORMAL), VIEW));
		a = smoothstep(0.12, 0.85, UV.y + (n - 0.5) * 0.55) * (1.0 - smoothstep(0.985, 1.0, UV.y));
		a *= smoothstep(0.04, 0.55, facing) * (layer.x < 0.5 ? 0.20 : 0.25) * mix(0.55, 1.25, n);
		// from ahead or behind only the disc shows, or the edges of the bells would look like the rings of a target
		a *= smoothstep(0.94, 0.62, abs(dot(forward, VIEW))) * (layer.x < 0.5 ? 1.0 : smoothstep(0.86, 0.45, abs(dot(forward, VIEW))));
	} else if (layer.y < 1.5) {
		a = (1.0 - smoothstep(0.55, 1.0, UV.y + (n - 0.5) * 0.35)) * smoothstep(0.08, 0.40, UV.y) * smoothstep(0.1, 0.9, abs(dot(normalize(NORMAL), VIEW))) * 0.46 * mix(0.35, 1.4, n);
	} else {
		a = smoothstep(0.0, 0.16, UV.y) * (1.0 - smoothstep(0.35, 1.0, UV.y + (n - 0.5) * 0.7)) * (1.0 - smoothstep(0.5, 1.0, UV.x + (flakes - 0.5) * 0.4)) * 0.36 * mix(0.35, 1.35, n);
	}
	ALBEDO = SHINE(light * (0.82 + 0.30 * n));
	ALPHA = clamp(a * look.x, 0.0, 0.92);
}
