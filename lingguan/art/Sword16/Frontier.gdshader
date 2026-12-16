shader_type spatial;
render_mode unshaded,cull_disabled;
uniform sampler2D slate:source_color,repeat_enable,filter_linear_mipmap_anisotropic;
uniform sampler2D pine:repeat_disable,filter_linear_mipmap;
uniform vec2 waypoint=vec2(0.);
uniform float guided=0.;
uniform float road_season=0.;
uniform float gate_sealed_side=0.;
uniform vec4 canal_sites;
uniform float canal_choice=0.;
uniform float canal_course=0.;
uniform float canal_guide=1.;
uniform sampler2D runes:repeat_disable,filter_linear;
uniform vec2 stall=vec2(-2.35,-2.05);
uniform vec2 walker=vec2(0.);
uniform float reach=1.42;
uniform vec2 court_half=vec2(20.,5.75);
uniform float seal_id=0.;
uniform float touching=0.;
varying vec2 ground;
#include "res://art/Sword16/CourtLight.gdshaderinc"
#include "res://art/Sword16/BloodPassage.gdshaderinc"
void vertex(){ground=(MODEL_MATRIX*vec4(VERTEX,1.)).xz;}
float line(float x,float w){return 1.-smoothstep(w-.013,w+.012,abs(x));}
float flame(vec2 p){
    return 1.-smoothstep(.0,1.,dot(p,p));
}
float canopy(vec2 v){
    vec2 p=v*vec2(.081,.099)+vec2(.42,.44);
    vec2 edge=min(p,vec2(1.)-p);
    return textureLod(pine,p,2.45).a*smoothstep(.0,.08,min(edge.x,edge.y));
}
// The wayfinding marks lie on the same stone as the feet. Reuse the
// game's original seal plate at a readable scale (it has no mip chain).
float pressed_seal(vec2 local,vec2 cell) {
    vec2 uv=(cell+clamp(local*.473+.500,vec2(.016),vec2(.984)))/3.;
    vec2 tap=vec2(.00086,.00074);
    float print_a=textureLod(runes,uv+tap,0.).r+textureLod(runes,uv-tap,0.).r;
    tap.y=-tap.y;
    float print_b=textureLod(runes,uv+tap,0.).r+textureLod(runes,uv-tap,0.).r;
    return smoothstep(.14,.91,.25*(print_a+print_b))*(1.-smoothstep(.95,1.,max(abs(local.x),abs(local.y))));
}
vec3 weave(vec3 stone,vec2 p,float grain,float season) {
    // A faded trade cloth runs from the stair into the exchange.
    float u=p.x+.025*sin(4.1*p.y)+.019*sin(5.9*p.y);
    float v=p.y+.032*sin(5.1*p.x)+.013*sin(8.3*p.x);
    float outer=abs(u)-1.065;
    float cut=max(outer,max(v-1.,-v-3.69));
    float warp=u+.072*sin(3.11*v+.3*u);
    float fold=.79+.25*grain+.079*sin(warp*10.)+.078*sin(warp*16.-v*2.4);
    fold*=1.-.32*line(warp-.24,.055)-.13*line(warp+.66,.072);
    fold+=.034*sin(v*35.+u*1.01)+.045*sin(u*70.+v*.53);
    vec3 dye=season<.5 ? vec3(.088,.190,.235)
        : season<1.5 ? vec3(.271,.113,.124) : vec3(.142,.119,.142);
    vec3 cotton=mix(dye,stone,.20)*fold;
    vec3 floss=vec3(.59,.364,.19)*fold;
    float hem=max(line(outer+.185,.016),line(outer+.076,.030));
    float diagonal=abs(fract((v+abs(u)*.93)*2.)-.5);
    float motif=smoothstep(.07,.24,diagonal)*(1.-smoothstep(.037,.069,abs(outer+.125)));
    cotton=mix(cotton,floss,max(hem*.88,motif*.49));
    float crewel=line(abs(fract(v+.45)*2.-1.)*.39+abs(u)-.48,.018)*smoothstep(.73,1.24,-v);
    cotton=mix(cotton,floss,crewel*.42);
    float key=line(abs(u)*.15+v-.83,.024)*(1.-smoothstep(.73,.89,abs(u)));
    key+=line(abs(u)*.18+v-.72,.014)*(1.-smoothstep(.48,.85,abs(u)));
    cotton=mix(cotton,floss,key);
    float trim=fract((u+.021)*10.1);
    float tassel=line(trim-.5,.335)*(1.-smoothstep(.118,.155,v-1.+.035*sin(11.*u)));
    vec3 outpaint=stone*(.49+.51*smoothstep(.025,.17,max(outer-.015,max(v-1.055,-v-3.675))));
    outpaint=mix(outpaint,floss,tassel*(1.-smoothstep(.97,1.04,abs(u)))*step(.98,v));
    return mix(outpaint,cotton,1.-smoothstep(-.021,.021,cut));
}
vec3 guide_road(vec3 base,vec2 q,float grain,float season) {
    vec2 a=abs(q);
    if(a.x<1.82 && a.y<1.35 && !(season>.5 && season<1.5 && canal_choice>.5)) {
        bool shop=seal_id<1.5;
        vec2 cell=shop?vec2(1.):seal_id<2.5?vec2(1.,0.):vec2(2.);
        float motif=pressed_seal(q/(shop?.739:.941),cell);
        float worn=clamp(.43+.82*grain,.49,.96);
        if(!shop) base*=1.-.60*flame(q*.82);
        vec3 ink=shop?vec3(.92,.685,.376):seal_id<2.5?vec3(.745,.916,.96):vec3(.995,.707,.382);
        base=mix(base,ink,motif*worn*(.83+.15*touching));
        // Brush nubs pick up light only from a real F interaction.
        float knot=line(a.x-reach,.054)*(1.-smoothstep(.08,.20,a.y));
        float curl=line(a.x-reach+.16*a.y,.021)*(1.-smoothstep(.12,.455,a.y));
        float spot=flame(vec2((a.x-reach)*2.1,a.y*1.2));
        base+=ink*(.15+.60*touching)*max(knot,curl);
        base+=ink*.15*spot*touching;
    }
    vec2 path=waypoint-walker;
    float span=length(path);
    if(span>3.55) {
        vec2 dir=path/span;
        vec2 d=q+path;
        vec2 s=vec2(dot(d,dir)-2.75,dot(d,vec2(-dir.y,dir.x)));
        float width=abs(s.y);
        float slice=line(s.x+.95*width+.66*width*width,.072)*(1.-smoothstep(.07,.40,width));
        slice+=.61*line(s.x+1.08*width+.27,.040)*(1.-smoothstep(.05,.26,width));
        float alpha=smoothstep(3.55,4.32,span);
        base*=1.-alpha*flame(s*vec2(1.3,1.7)+vec2(.38,0.))*.32;
        base+=vec3(.77,.621,.36)*alpha*slice;
    }
    return base;
}
// The city uses hand-cut bond courses; the inner hall changes to chamfered
// basalt and recessed bronze keys. Scuff is sampled in world space, never
// with the tile's discontinuous local UV. Keep footsteps a clear value.
vec3 dressed_flags(vec2 p,float grain,float dust,bool forge){
    vec2 cell=forge?vec2(2.35):vec2(3.64,1.34);
    vec2 wear=vec2(.126*grain-.041,.147*dust-.05);
    vec2 tile=p+vec2(.5,.12)+wear+vec2(.021*sin(p.y*5.3),.016*sin(p.x*3.66));
    if(!forge) tile.x+=floor(tile.y/cell.y)*1.337;
    vec2 q=(fract(tile/cell)-.5)*cell;
    vec2 edge=cell*.5-abs(q);
    float gap=min(edge.x,edge.y);
    float notch=(edge.x+edge.y);
    if(forge)gap=min(gap,(notch-.636)*.7071);
    // Veins remain visible inside a flag, but the old parallel brick joints
    // do not show through a second, conflicting floor plan.
    float chip=fract(dot(floor(tile/cell),vec2(.371,.693)));
    float value=.77+.16*chip+.43*(grain-.32)+.57*(dust-.30);
    float mortar=1.-smoothstep(.004,.063,gap);
    float lip=line(gap-.052,.019);
    vec3 tint=forge?vec3(.241,.220,.234):vec3(.291,.273,.253);
    float patina=smoothstep(.24,.49,grain+.51*dust-.11);
    vec3 stone=tint*value*(1.-.271*mortar);
    stone*=mix(vec3(.871,.857,.947),vec3(1.106,1.056,.985),patina);
    float slope=step(0.,edge.x<edge.y?-q.x:q.y);
    stone+=tint*(.047+.125*slope)*lip;
    if(forge && notch<.636) {
        float key=1.-smoothstep(.31,.585,notch);
        float bevel=line(notch-.475,.026)+line(notch-.394,.010);
        stone=mix(stone,vec3(.259,.218,.183)*value,key*.81);
        stone+=vec3(.107,.079,.048)*value*bevel;
    }
    return stone;
}
// Inset curbs run beside, not across, the dodge lane. A knot on the city
// railing and the narrow worn channels at the forge replace the icy silt.
vec3 curb(vec3 base,vec2 p,float dust,float grain,float season){
    float row=abs(p.y)-4.84;
    float grit=grain+.56*dust;
    if(season<.5) {
        float drift=.32*sin(.91*p.x+sign(p.y))+.22*sin(2.12*p.x);
        float edge=.49+drift+.74*(.55-grit);
        float snow=smoothstep(edge-.25,edge+.18,row);
        return mix(base,vec3(.385,.475,.516)*(.71+.53*grit),snow*.64);
    }
    float inset=abs(row);
    float iron=line(inset-.341,.057);
    float thread=line(inset-.298,.015)+line(inset-.217,.021);
    float band=1.-smoothstep(.313,.393,inset);
    base*=1.-.29*iron-.21*band;
    float run=abs(fract((p.x+1.31)*.669)-.5)*1.49;
    float key=0.;
    if(season<1.5){
        // Stepped copper key fret, recessed and worn through at the corners.
        float elbow=max(run-.504,inset-.137);
        float rim=max(abs(run-.296)-.101,inset-.063);
        key=line(elbow,.025)+line(rim,.015);
        key+=line(inset-.096,.014)*(1.-smoothstep(.11,.14,run));
    }else{
        key=line(run-.60,.032)+line(run-.53,.018);
        key+=line(inset,.026);
    }
    return base+vec3(.212,.147,.074)*grit*(thread+.72*band*key);
}
// Only the physically closed shoulder of the crossing receives a gate
// shadow. No decorative seal or repeated arrow can look like a waypoint.
vec3 shut_gate(vec3 base,vec2 p,float grain){
    float d=p.x*gate_sealed_side-18.80;
    if(d<-.10)return base;
    float plank=abs(fract((p.y+.6)*1.9)-.5);
    float end=1.-smoothstep(.32,.492,plank);
    float ridge=line(d-.047,.038)+line(d-.28,.024);
    float nails=line(d-.151,.041)*(1.-smoothstep(.042,.113,plank));
    vec3 slats=vec3(.084,.068,.063)*(.62+grain+.46*end);
    slats+=vec3(.048,.037,.028)*(1.-smoothstep(.13,.29,d));
    slats+=vec3(.386,.278,.141)*(ridge*.72+nails);
    return mix(base,slats,smoothstep(-.092,.013,d));
}
#include "res://art/Sword16/Crossings.gdshaderinc"
#include "res://art/Sword16/Floodcourse.gdshaderinc"
vec3 road_stone(vec2 p,float dust,float grain,float season){
    vec2 a=abs(p);
    vec3 shade;
    if(season<.5) {
        vec3 stone=texture(slate,p/vec2(26.7,18.78)).rgb;
        shade=stone*vec3(.524,.645,.709)+vec3(.031,.049,.063);
        shade*=.84+.26*grain+.22*dust;
    }else shade=dressed_flags(p,grain,dust,season>1.5);
    if(a.y>4.34)shade=curb(shade,p,dust,grain,season);
    bool copper=season>.5 && season<1.5;
    if(copper) {
        shade=canal_bridge(shade,p,grain,dust);
        shade=drum_ford(shade,p,grain,dust);
    }
    if(season>1.5)shade=altar_path(shade,p,grain,dust);

    // Three stretches within every crossing: bough canopy on the west,
    // merchant's open courtyard, a slatted shadow from the east watchtower.
    float channel=p.y+.35*p.x;
    float clear=1.-smoothstep(.4,6.15,abs(channel));
    float shade_bank=smoothstep(2.75,6.13,a.y+.48*sin(1.71+p.x*.72));
    float bough=canopy(p+vec2(13.,3.5))+canopy(vec2(8.,3.8)-p);
    float pier=abs(fract((p.x-.48*p.y)*.218+.22)-.5);
    float screen=1.-smoothstep(.069,.192,pier);
    float eave=smoothstep(3.8,7.2,p.x)*(1.-smoothstep(14.,18.,p.x));
    float roof=screen*eave*(1.-smoothstep(-3.,1.05,p.y));
    float lit=.92+.18*clear-.18*shade_bank;
    lit-=min(1.,bough)*(season<.5?.344:.205);
    lit-=roof*(season<.5?.154:.286);
    shade*=lit;
    if(season>1.5){
        float flank=smoothstep(2.7,5.73,a.y);
        shade=mix(shade,shade*vec3(1.16,.891,.803),flank);
    }
    vec2 light=court_values(p);
    shade*=1.-.097*light.y;
    vec3 warmth=season<.5 ? vec3(.207,.099,.022)
        : season<1.5 ? vec3(.182,.103,.035) : vec3(.225,.089,.014);
    shade+=warmth*light.x*(.68+.37*grain+.38*dust);
    shade+=vec3(.018,.038,.050)*clear*(1.-light.x);

    // True rail/post contact. Keep the sill at the actual movement limit.
    float wall=p.y>0.?6.74:6.12;
    float hem=1.-smoothstep(.10,.57,abs(a.y-wall));
    float drift=clamp((6.74-p.y)*.97,0.,.63);
    float upright=abs(fract((p.x-drift)*.5+.5)-.5)*2.;
    float post=(1.-smoothstep(.10,.38,upright))*(1.-smoothstep(.34,.67,abs(p.y-6.56)));
    float shade_post=1.-smoothstep(.09,.46,abs(a.x-20.46));
    shade*=1.-.31*max(hem,shade_post)-.18*post;
    vec2 textile=(p-stall)*vec2(1.25,1.89)+vec2(0.,3.30);
    if(!copper && abs(textile.x)<1.36 && textile.y<1.31 && textile.y> -3.91)
        shade=weave(shade,textile,dust,season);
    if(season<.5)shade=broken_parapet(shade,p,grain,dust);
    shade=shut_gate(shade,p,grain);
    if(copper) {
        if(canal_choice>.5)shade=canal_latch(shade,p);
        else if(abs(canal_course)>.5 && canal_guide>0.)shade=mix(shade,dry_bank(shade,p),canal_guide);
    }
    if(guided>.5) shade=guide_road(shade,p-waypoint,dust,season);
    vec2 margins=a-court_half;
    float boundary=max(margins.x,margins.y);
    // A sunken ledge, not black letterbox beyond the limits. Keep light
    // visible under the lantern gate even on ultrawide displays.
    if(boundary>=-.12) {
        float side=margins.x>margins.y ? p.y : p.x;
        float shelf=1.-smoothstep(.66,1.12,boundary+.11*sin(side*1.43));
        float chips=clamp(.95*grain+.64*dust,.11,.98);
        vec3 mineral=season<.5?vec3(.126,.163,.173):
            season<1.5?vec3(.147,.123,.113):vec3(.137,.098,.094);
        vec3 bank=mix(vec3(.036,.051,.067),mineral,chips);
        bank+=mineral*.28*shelf+warmth*light.x*(.66+grain);
        float foundation=1.-smoothstep(.20,.53,abs(boundary-.30));
        bank*=1.-.37*foundation;
        if(season>.5 && season<1.5)bank=canal_water(bank,p,grain,dust);
        if(season<.5)bank=broken_parapet(bank,p,grain,dust);
        float sill=line(boundary-.069,.044);
        shade=mix(shade,bank,smoothstep(-.076,.43,boundary));
        shade=shade*(1.-sill*.29)+mineral*.35*sill;
    }
    return shade;
}

void fragment(){
    vec2 p=ground;
    float dust=texture(slate,p*.42+vec2(.7,.32)).g;
    float grain=texture(slate,vec2(.78*p.x+.63*p.y,.78*p.y-.63*p.x)*.168+.31).g;
    if(blood_passage<.5)ALBEDO=road_stone(p,dust,grain,road_season);
    else{
        float iron=blood_iron(p);
        // Only the fixed joints evaluate both bonds. No per-frame blend
        // or screen-space effect. Never paint the sill as a prompt or omen.
        vec3 stone;
        if(iron<=0.)stone=road_stone(p,dust,grain,1.);
        else if(iron>=1.)stone=road_stone(p,dust,grain,2.);
        else stone=mix(road_stone(p,dust,grain,1.),road_stone(p,dust,grain,2.),iron);
        float joints=(line(p.x-blood_sill-.30,.021)+line(p.x-blood_sill+.29,.024))*
            (1.-smoothstep(.78,1.01,abs(p.y+.5)));
        ALBEDO=stone+vec3(.083,.058,.039)*joints*(.53+.59*grain);
    }
}
