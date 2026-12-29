shader_type canvas_item;

// RimWorld-style modular crew palette tint shader.
// Preserves dark charcoal outlines and near-black eyes while cleanly tinting neutral/midtone zones.
uniform vec4 tint_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float tint_strength : hint_range(0.0, 1.0) = 0.0;
uniform float outline_threshold : hint_range(0.0, 0.4) = 0.18;

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	float lum = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
	float mask = smoothstep(outline_threshold, outline_threshold + 0.14, lum);
	vec3 tinted = mix(tex.rgb, tex.rgb * tint_color.rgb, tint_strength * mask);
	COLOR = vec4(tinted, tex.a * tint_color.a) * COLOR;
}
