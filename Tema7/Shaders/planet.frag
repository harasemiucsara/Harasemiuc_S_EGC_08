#version 330 core


in vec3 vColor;     
in vec2 vUV;
in vec3 vLocalPos;  
uniform bool uShowUV;
uniform float uTime;          

uniform vec3 uSeed;           
uniform float uSeaLevel;      
uniform float uIceLat;       
uniform float uScale;        
uniform int uOctaves;        
uniform float uSpin;          
uniform float uCloudSpeed;     
uniform float uCloudAmount;   

out vec4 FragColor;

float hash(vec3 p)
{
    p = fract(p * 0.3183099 + vec3(0.1));
    p *= 17.0;
    return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float valueNoise(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    vec3 u = f * f * (3.0 - 2.0 * f);

    float c000 = hash(i);
    float c100 = hash(i + vec3(1.0, 0.0, 0.0));
    float c010 = hash(i + vec3(0.0, 1.0, 0.0));
    float c110 = hash(i + vec3(1.0, 1.0, 0.0));
    float c001 = hash(i + vec3(0.0, 0.0, 1.0));
    float c101 = hash(i + vec3(1.0, 0.0, 1.0));
    float c011 = hash(i + vec3(0.0, 1.0, 1.0));
    float c111 = hash(i + vec3(1.0, 1.0, 1.0));

    float x00 = mix(c000, c100, u.x);
    float x10 = mix(c010, c110, u.x);
    float x01 = mix(c001, c101, u.x);
    float x11 = mix(c011, c111, u.x);

    float y0 = mix(x00, x10, u.y);
    float y1 = mix(x01, x11, u.y);

    return mix(y0, y1, u.z);
}

float fbm(vec3 p, int octaves)
{
    float sum = 0.0;
    float amplitude = 0.5;
    float norm = 0.0;
    for (int i = 0; i < 8; i++)
    {
        if (i >= octaves) break;
        sum += amplitude * valueNoise(p);
        norm += amplitude;
        p *= 2.0;
        amplitude *= 0.5;
    }
    return sum / norm;
}

vec3 rotateY(vec3 p, float a)
{
    float c = cos(a);
    float s = sin(a);
    return vec3(p.x * c - p.z * s, p.y, p.x * s + p.z * c);
}

void main()
{
    if (uShowUV)
    {
        FragColor = vec4(vUV, 0.0, 1.0);
        return;
    }

    vec3 n = normalize(vLocalPos);
    vec3 q = rotateY(n, uTime * uSpin);   

    float h = fbm(q * uScale + uSeed, uOctaves);
    float e = h - uSeaLevel;             

    vec3 shallow = vec3(0.12, 0.55, 0.75);
    vec3 deep    = vec3(0.02, 0.10, 0.35);
    vec3 ocean = mix(shallow, deep, smoothstep(0.0, 0.18, -e));

    vec3 sand   = vec3(0.85, 0.78, 0.52);
    vec3 grass  = vec3(0.35, 0.62, 0.22);
    vec3 forest = vec3(0.08, 0.35, 0.12);
    vec3 rock   = vec3(0.45, 0.40, 0.35);
    vec3 snow   = vec3(0.95, 0.96, 0.98);

    vec3 land = sand;
    land = mix(land, grass,  smoothstep(0.02, 0.05, e));
    land = mix(land, forest, smoothstep(0.08, 0.12, e));
    land = mix(land, rock,   smoothstep(0.15, 0.19, e));
    land = mix(land, snow,   smoothstep(0.22, 0.26, e));

    float coast = smoothstep(-0.004 - fwidth(e), 0.004 + fwidth(e), e);   // tarm neted
    vec3 color = mix(ocean, land, coast);

    float jag = fbm(q * uScale * 3.0 + uSeed + vec3(11.3), 4) - 0.5;
    float lat = abs(n.y) + jag * 0.25;
    float w = 0.015 + fwidth(lat);
    float ice = smoothstep(uIceLat - w, uIceLat + w, lat);
    color = mix(color, vec3(0.93, 0.96, 1.0), ice);

    vec3 c = rotateY(n, uTime * (uSpin + uCloudSpeed));
    float cl = fbm(c * 3.5 + uSeed * 0.37 + vec3(7.7, 3.1, 5.3), 5);
    float cloud = smoothstep(0.50, 0.68, cl) * uCloudAmount;
    color = mix(color, vec3(1.0), cloud * 0.9);

    FragColor = vec4(color * (vec3(0.25) + 0.75 * vColor), 1.0);
}