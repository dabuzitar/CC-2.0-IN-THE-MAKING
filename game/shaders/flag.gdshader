shader_type spatial;
render_mode cull_disabled, diffuse_burley;

// A cloth flag that waves in the wind.
#include "res://shaders/shared.gdshaderinc"
uniform sampler2D flag_tex : source_color, filter_linear_mipmap;
uniform float wind = 0.4;
varying vec3 world;

void vertex() {
	float x = UV.x, t = TIME * (3.0 + wind * 3.0) + MODEL_MATRIX[3].x;
	float amp = x * (0.10 + 0.16 * wind) * 1.2;
	VERTEX.z += sin(x * 6.0 - t) * amp + sin(x * 11.0 - t * 1.6 + UV.y * 2.0) * amp * 0.35;
	VERTEX.y -= x * x * 0.25 * (1.0 - min(wind, 1.0) * 0.6);
	float slope = cos(x * 6.0 - t) * amp * 3.0;
	NORMAL = normalize(vec3(-slope, 0.0, 1.0));
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 c = texture(flag_tex, UV).rgb;
	if (!FRONT_FACING) NORMAL = -NORMAL;
	float s = seen(world.xz);
	ALBEDO = c * s;
	BACKLIGHT = c * 0.4 * s;
	ROUGHNESS = 0.85;
	SPECULAR = 0.1;
	EMISSION = c * 0.06 * s;
}
