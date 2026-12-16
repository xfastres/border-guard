// Fixed geography shared by W20 and Blood Hall: copper landing, a keyed
// iron threshold at the real west sill, then the Hall's processional court.
// The canal's normal wetted edges stay copper, not a second mortar pattern.
uniform float blood_passage=0.;
uniform float blood_sill=-17.8;
float blood_iron(vec2 p){
    if(blood_passage<.5)return step(1.5,road_season);
    float tooth=.078*(2.*step(.5,fract((p.y+.43)*.68))-1.);
    float seam=p.x-blood_sill-tooth;
    float block=smoothstep(-.15,.13,seam)*(1.-smoothstep(.79,1.19,seam));
    float halls=smoothstep(-12.1,-9.6,p.x);
    float wet=(1.-smoothstep(2.18,2.60,abs(p.y)))*(1.-smoothstep(1.60,2.15,p.x));
    return max(block,halls)*(1.-wet);
}
