shader_type spatial;
render_mode unshaded,cull_disabled;
uniform sampler2D slate:source_color,repeat_enable,filter_linear_mipmap;
uniform float road_season=0.;
varying vec3 world;
varying vec3 normal_ws;
varying vec3 object_pt;
#include "res://art/Sword16/CourtLight.gdshaderinc"
#include "res://art/Sword16/BloodPassage.gdshaderinc"
void vertex(){
    world=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    normal_ws=normalize(MODEL_NORMAL_MATRIX*NORMAL);
    object_pt=VERTEX;
}
void fragment(){
    float iron=blood_iron(world.xz);
    vec3 axis=abs(normal_ws);
    vec2 pt=axis.y>.58?world.xz:axis.x>axis.z?world.zy:world.xy;
    float rock=texture(slate,pt*.136).g;
    vec3 key=normalize(vec3(-.37,.84,.39));
    float light=.41+.72*max(dot(normal_ws,key),0.);
    vec3 patina=COLOR.rgb*(.88+.4*rock)*light*vec3(.87,.935,1.06);
    float snow=smoothstep(.75,.98,normal_ws.y)*smoothstep(.23,.69,rock);
    if(road_season<.5)patina+=vec3(.14,.166,.171)*snow;
    else patina*=mix(vec3(1.08,.98,.863),vec3(.925,.802,.784),iron);
    // Granite receives the same slate-blue bounce as the paving. Keep a
    // short rim of snow, not a row of bright flat buttons around the fight.
    float masonry=1.-smoothstep(.08,.19,abs(COLOR.r-COLOR.b));
    float rim=smoothstep(.88,1.,normal_ws.y)*(.34+.66*rock);
    vec3 ore=road_season<.5 ? vec3(.605,.691,.736)
        : mix(vec3(.692,.634,.586),vec3(.549,.492,.545),iron);
    vec3 rail=patina*ore+vec3(.011,.023,.029);
    rail+=vec3(.015,.021,.025)*rim;
    rail*=.71+.29*smoothstep(-.13,.85,world.y);
    patina=mix(patina,rail,masonry);
    // Wall and floor share authored lamps. The former eight-unit pattern
    // lit empty masonry while actual lanterns had no ground contact.
    float amber=court_values(world.xz).x;
    patina+=vec3(.186,.079,.023)*amber*(.45+.55*rock)*masonry;
    // Desaturate only fallen red pigment on the floor. On the bough
    // preserve the stronger leaf clusters and the low dark branches.
    float ink=smoothstep(.081,.24,COLOR.r-max(COLOR.g,COLOR.b));
    float fallen=1.-smoothstep(.08,.14,world.y);
    float red=dot(patina,vec3(.39,.42,.19));
    vec3 ochre=vec3(.115,.11,.106)+vec3(.66,.48,.36)*red;
    if(road_season>.5)
        ochre=mix(vec3(.118,.096,.059)+vec3(.94,.738,.384)*red,
            vec3(.142,.127,.108)+vec3(.634,.495,.42)*red,iron);
    vec3 leaf=patina*vec3(.77,.89,.86)+vec3(.026,.040,.038);
    float fringe=smoothstep(2.65,5.48,max(abs(world.z),abs(world.x)-14.5));
    float ink_wash=fallen*(.94-.235*fringe);
    patina=mix(patina,mix(leaf,ochre,ink_wash),ink);
    // Lamp paper and coals are lit from the core. Their outer rim
    // remains a dark red-brown, distinct from the attack boundary.
    float fire=1.-smoothstep(.04,.23,COLOR.a);
    float heat=1.-smoothstep(.035,.68,length(object_pt.xz));
    float paper=1.-smoothstep(1.28,1.46,object_pt.y);
    float wick=mix(sqrt(heat),.5+.43*(1.-smoothstep(.0,.53,abs(object_pt.y-.88))),paper);
    wick=.17+.70*wick+.34*rock-.10*(1.-normal_ws.y);
    vec3 lamp=mix(vec3(.28,.103,.064),vec3(1.,.76,.37),clamp(wick,0.,1.));
    float fog=smoothstep(7.7,14.,abs(world.z));
    vec3 surface=court_actor(patina,world.xz,.56);
    float breath=.957+.026*sin(TIME*3.57+world.x)+.017*sin(TIME*6.14+world.z);
    // Authored beacons: paint gold stiles into the vermilion faces. The
    // flicker belongs to the wick only; the silhouette remains stable.
    vec3 material=mix(surface,lamp*breath,fire)*mix(1.,.68,fog);
    if(COLOR.a>.31 && COLOR.a<.75){
        float h=object_pt.y;
        vec2 a=abs(object_pt.xz);
        float rib=min(a.x,a.y);
        material=COLOR.rgb*(.763+.44*rock)*(.64+.472*max(.0,dot(key,normal_ws)));
        if(COLOR.a<.46) {
            float wick_center=1.-smoothstep(.0,.387,length(object_pt.xz));
            float core=road_season<.5?.62:.135+.606*wick_center;
            material=mix(COLOR.rgb,vec3(1.,.861,.524),core)*breath;
            if(road_season<.5){
                float frame=1.-smoothstep(.012,.048,abs(rib-.143));
                material*=1.-.716*frame;
            }
        }else if(h>.41 && h<1.66 && road_season>.5 && iron<1.) {
            float brace=1.-smoothstep(.021,.042,abs(rib+.32*abs(h-1.18)-.181));
            float edge=1.-smoothstep(.012,.039,abs(rib-.237));
            material+=vec3(.430,.311,.139)*max(brace,edge)*(1.-iron);
        }
    }
    ALBEDO=material;
}
