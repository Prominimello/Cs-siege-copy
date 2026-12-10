// Universal weapon / knife skin shader.
// pattern: 0 solid, 1 camo, 2 stripes, 3 hex/carbon, 4 fade, 5 doppler, 6 animated flow,
//          7 marble, 8 animated circuit, 9 pixel camo, 10 animated fire, 11 gem
// If use_tex is true the albedo texture (res://assets/skins/<style>.png) is used instead.
shader_type spatial;
render_mode blend_mix, cull_back, diffuse_burley, specular_schlick_ggx;

uniform int pattern = 0;
uniform vec4 color_a : source_color = vec4(0.2, 0.2, 0.2, 1.0);
uniform vec4 color_b : source_color = vec4(0.1, 0.1, 0.1, 1.0);
uniform vec4 color_c : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float scale = 4.0;
uniform float metal = 0.3;
uniform float rough = 0.5;
uniform float anim = 0.0;
uniform float emission = 0.0;
uniform float seed = 0.0;
uniform float wear = 0.0;
uniform bool use_tex = false;
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;

varying vec3 lpos;
varying vec3 lnrm;

void vertex() {
	lpos = VERTEX;
	lnrm = NORMAL;
}

float hash(vec3 p) {
	p = fract(p * 0.3183099 + vec3(0.1, 0.2, 0.3) + seed * 0.013);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise(vec3 x) {
	vec3 i = floor(x);
	vec3 f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i + vec3(0,0,0)), hash(i + vec3(1,0,0)), f.x),
				   mix(hash(i + vec3(0,1,0)), hash(i + vec3(1,1,0)), f.x), f.y),
			   mix(mix(hash(i + vec3(0,0,1)), hash(i + vec3(1,0,1)), f.x),
				   mix(hash(i + vec3(0,1,1)), hash(i + vec3(1,1,1)), f.x), f.y), f.z);
}

float fbm(vec3 p) {
	float v = 0.0; float a = 0.5;
	for (int i = 0; i < 5; i++) { v += a * noise(p); p *= 2.03; a *= 0.5; }
	return v;
}

void fragment() {
	vec3 p = lpos * scale;
	float t = TIME * anim;
	vec3 col = color_a.rgb;
	float m = metal;
	float r = rough;
	vec3 emit = vec3(0.0);

	if (use_tex) {
		vec3 n = abs(lnrm);
		vec2 uvp = n.x > n.y && n.x > n.z ? lpos.zy : (n.y > n.z ? lpos.xz : lpos.xy);
		col = texture(albedo_tex, uvp * scale * 0.25).rgb;
	} else if (pattern == 1) {
		float n1 = fbm(p * 0.8);
		float n2 = fbm(p * 0.8 + 17.0);
		col = n1 > 0.55 ? color_b.rgb : (n2 > 0.58 ? color_c.rgb : color_a.rgb);
	} else if (pattern == 2) {
		float w = sin(p.x * 2.0 + fbm(p * 0.7) * 6.0 + p.y * 0.6);
		col = mix(color_a.rgb, color_b.rgb, smoothstep(0.35, 0.55, w));
		col = mix(col, color_c.rgb, smoothstep(0.85, 0.95, fbm(p * 1.5)));
	} else if (pattern == 3) {
		vec2 q = p.xz + p.y;
		vec2 g = fract(q) - 0.5;
		float c = step(0.0, g.x * g.y);
		col = mix(color_a.rgb, color_b.rgb, c);
		col = mix(col, color_c.rgb, smoothstep(0.42, 0.5, max(abs(g.x), abs(g.y))));
	} else if (pattern == 4) {
		float k = clamp(lpos.z * 2.5 + 0.5 + fbm(p) * 0.25, 0.0, 1.0);
		col = k < 0.5 ? mix(color_a.rgb, color_b.rgb, k * 2.0) : mix(color_b.rgb, color_c.rgb, k * 2.0 - 1.0);
	} else if (pattern == 5) {
		float n = fbm(p * 1.2);
		col = mix(color_c.rgb, mix(color_a.rgb, color_b.rgb, smoothstep(0.3, 0.7, fbm(p * 0.6 + 4.0))), smoothstep(0.2, 0.55, n));
		float sp = step(0.985, hash(floor(p * 9.0)));
		col += sp * 0.6;
	} else if (pattern == 6) {
		float n = fbm(p * 0.7 + vec3(t, t * 0.6, -t * 0.4));
		float bands = 0.5 + 0.5 * sin(n * 12.0 + t * 3.0);
		col = mix(color_c.rgb, mix(color_a.rgb, color_b.rgb, bands), smoothstep(0.25, 0.6, n));
		emit = col * emission * smoothstep(0.55, 0.9, bands) * smoothstep(0.35, 0.6, n);
	} else if (pattern == 7) {
		float n = fbm(p + fbm(p * 2.0) * 2.0);
		col = n < 0.45 ? mix(color_a.rgb, color_b.rgb, n / 0.45) : mix(color_b.rgb, color_c.rgb, (n - 0.45) / 0.55);
	} else if (pattern == 8) {
		vec3 g = fract(p) - 0.5;
		float lines = min(min(abs(g.x), abs(g.y)), abs(g.z));
		float pulse = 0.5 + 0.5 * sin((p.x + p.y + p.z) * 1.2 - t * 6.0);
		col = color_c.rgb;
		float l = 1.0 - smoothstep(0.0, 0.06, lines);
		vec3 lc = mix(color_a.rgb, color_b.rgb, pulse);
		col = mix(col, lc, l);
		emit = lc * l * emission * (0.4 + pulse);
	} else if (pattern == 9) {
		vec3 q = floor(p);
		float n = hash(q);
		float n2 = hash(floor(p * 0.5) + 3.0);
		col = n2 > 0.6 ? color_b.rgb : (n > 0.65 ? color_c.rgb : color_a.rgb);
	} else if (pattern == 10) {
		float rise = lpos.y * scale * 2.0 - t * 4.0;
		float n = fbm(vec3(p.x * 1.5, rise, p.z * 1.5));
		float heat = smoothstep(0.35, 0.75, n);
		col = mix(color_c.rgb, mix(color_a.rgb, color_b.rgb, smoothstep(0.6, 0.9, n)), heat);
		emit = col * heat * emission;
	} else if (pattern == 11) {
		float n = fbm(p * 1.5);
		float facets = abs(sin(dot(floor(p * 2.0), vec3(1.7, 3.1, 2.3))));
		col = mix(color_c.rgb, mix(color_a.rgb, color_b.rgb, facets), smoothstep(0.25, 0.6, n));
	}

	// wear: scratches expose a lighter base metal near edges (approximate with noise)
	float scratch = smoothstep(1.0 - wear * 0.35, 1.0, fbm(p * 6.0 + 9.0));
	col = mix(col, vec3(0.55), scratch);

	ALBEDO = col;
	METALLIC = mix(m, 0.9, scratch);
	ROUGHNESS = mix(r, 0.35, scratch);
	EMISSION = emit;
}
