shader_type sky;

// Sky with a sun and a layer of clouds. The clouds stand still, so that the light they give has to be worked out only once.
#include "res://shaders/colour.gdshaderinc"
uniform vec3 top : source_color = vec3(0.3, 0.5, 0.75);
uniform vec3 horizon : source_color = vec3(0.7, 0.8, 0.9);
uniform vec3 cloud_light : source_color = vec3(1.0);
uniform vec3 cloud_dark : source_color = vec3(0.55, 0.6, 0.68);
uniform float cover = 0.4;     // 0 = no clouds, 1 = closed
uniform float stars = 0.0;
uniform sampler2D cloud_map : repeat_enable, filter_linear_mipmap;

float heaps(vec2 p) {
	return textureLod(cloud_map, p * 0.11, 0.0).r * 0.55 + textureLod(cloud_map, p.yx * 0.27 + 0.3, 0.0).g * 0.28 + textureLod(cloud_map, p * 0.71 + 0.6, 0.0).b * 0.17;
}

void sky() {
	float up = max(EYEDIR.y, 0.0);
	vec3 c = mix(horizon, top, pow(up, 0.45));
	if (LIGHT0_ENABLED) {
		float near = max(0.0, dot(EYEDIR, LIGHT0_DIRECTION));
		c += LIGHT0_COLOR * (pow(near, 900.0) * 6.0 + pow(near, 24.0) * 0.10) * (1.0 - 0.8 * cover);
	}
	if (stars > 0.0) {
		vec3 q = floor(EYEDIR * 260.0);
		float s = fract(sin(dot(q, vec3(12.9898, 78.233, 37.719))) * 43758.5453);
		c += vec3(smoothstep(0.9982, 1.0, s) * stars * smoothstep(0.02, 0.3, up));
	}
	if (EYEDIR.y > 0.005 && cover > 0.0) {
		vec2 p = EYEDIR.xz / (EYEDIR.y + 0.09) * 1.15;
		float d = heaps(p), wide = mix(0.62, 0.28, cover);
		float body = smoothstep(wide, wide + 0.20, d);
		// the side towards the sun is brighter
		vec2 sun = LIGHT0_ENABLED ? normalize(LIGHT0_DIRECTION.xz + 1e-4) * 0.16 : vec2(0.1);
		float lit = clamp(0.62 + (d - heaps(p + sun)) * 3.4, 0.0, 1.0);
		vec3 white = mix(cloud_dark, cloud_light, lit * (1.0 - 0.45 * smoothstep(0.1, 0.5, d - wide)));
		c = mix(c, white, body * smoothstep(0.0, 0.16, EYEDIR.y) * 0.92);
	}
	COLOR = c;
}
