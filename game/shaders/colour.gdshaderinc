// Colours written into the shaders are meant as linear light. The light renderer for weak
// computers paints screen colours directly, so there they have to be converted.
#define INK(c) (OUTPUT_IS_SRGB ? pow(max(c, vec3(0.0)), vec3(0.4545)) : (c))
// The same for finished colours that may be brighter than the screen: they fade to white instead of being cut off.
#define SHINE(c) (OUTPUT_IS_SRGB ? pow(vec3(1.0) - exp(max(c, vec3(0.0)) * -1.25), vec3(0.4545)) : (c))
