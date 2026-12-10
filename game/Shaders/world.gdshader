// Procedural world surfaces (no textures needed). kind:
// 0 concrete, 1 wood planks, 2 floor tiles, 3 grass/dirt ground, 4 asphalt, 5 plaster, 6 metal, 7 carpet, 8 snow, 9 painted
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform int kind = 0;
uniform vec4 tint : source_color = vec4(0.7, 0.7, 0.7, 1.0);
uniform vec4 tint2 : source_color = vec4(0.5, 0.5, 0.5, 1.0);
uniform float scale = 1.0;
uniform bool use_tex = false;
uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_enable;

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float hash2(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float n2(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash2(i), hash2(i + vec2(1, 0)), f.x), mix(hash2(i + vec2(0, 1)), hash2(i + vec2(1, 1)), f.x), f.y);
}
float fbm2(vec2 p) { float v = 0.0; float a = 0.5; for (int i = 0; i < 4; i++) { v += a * n2(p); p *= 2.1; a *= 0.5; } return v; }

vec2 plane_uv(vec3 p, vec3 n) {
	vec3 a = abs(n);
	if (a.y > a.x && a.y > a.z) return p.xz;
	if (a.x > a.z) return p.zy;
	return p.xy;
}

void fragment() {
	vec2 uv = plane_uv(wpos, wnrm) * scale;
	vec3 c = tint.rgb;
	float r = 0.85; float m = 0.0;
	if (use_tex) {
		c = texture(tex, uv * 0.5).rgb * tint.rgb;
	} else if (kind == 0) {
		float n = fbm2(uv * 3.0);
		c = mix(tint.rgb * 0.85, tint.rgb * 1.08, n);
		c *= 1.0 - 0.15 * step(0.97, fract(uv.y * 0.5)) ;
		r = 0.9;
	} else if (kind == 1) {
		vec2 p = uv * vec2(1.0, 4.0);
		float plank = floor(p.y);
		float off = hash2(vec2(plank, 3.0));
		float grain = fbm2(vec2(p.x * 2.0 + off * 10.0, p.y * 12.0));
		c = mix(tint.rgb * 0.75, tint2.rgb, grain) * (0.85 + 0.3 * off);
		c *= 1.0 - 0.5 * (1.0 - smoothstep(0.0, 0.05, fract(p.y)));
		r = 0.75;
	} else if (kind == 2) {
		vec2 g = fract(uv * 1.0);
		vec2 id = floor(uv * 1.0);
		float e = min(min(g.x, g.y), min(1.0 - g.x, 1.0 - g.y));
		c = mix(tint.rgb, tint2.rgb, step(0.5, hash2(id)) * 0.35) * (0.9 + 0.1 * fbm2(uv * 6.0));
		c *= mix(0.55, 1.0, smoothstep(0.0, 0.025, e));
		r = 0.35;
	} else if (kind == 3) {
		float n = fbm2(uv * 0.6);
		float d = fbm2(uv * 4.0 + 7.0);
		c = mix(tint.rgb, tint2.rgb, smoothstep(0.35, 0.65, n)) * (0.85 + 0.25 * d);
		r = 0.95;
	} else if (kind == 4) {
		float n = fbm2(uv * 5.0);
		c = tint.rgb * (0.8 + 0.3 * n);
		c += step(0.985, hash2(floor(uv * 40.0))) * 0.15;
		r = 0.85;
	} else if (kind == 5) {
		c = tint.rgb * (0.94 + 0.08 * fbm2(uv * 2.0));
		float band = step(wpos.y, 1.0);
		c = mix(c, tint2.rgb, band);
		r = 0.8;
	} else if (kind == 6) {
		c = tint.rgb * (0.9 + 0.1 * fbm2(uv * vec2(1.0, 30.0)));
		r = 0.4; m = 0.8;
	} else if (kind == 7) {
		c = tint.rgb * (0.85 + 0.2 * fbm2(uv * 30.0));
		r = 1.0;
	} else if (kind == 8) {
		float n = fbm2(uv * 0.8);
		c = mix(tint.rgb, tint2.rgb, smoothstep(0.4, 0.7, n));
		r = 0.6;
	} else {
		c = tint.rgb * (0.95 + 0.05 * fbm2(uv * 3.0));
		r = 0.5;
	}
	ALBEDO = c;
	ROUGHNESS = r;
	METALLIC = m;
}
