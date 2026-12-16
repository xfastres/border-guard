// The entire spillway is a ford on flagstone. The water film, side lips
// and two dry landings give it depth without suggesting a pit to jump.
vec3 drum_ford(vec3 stone,vec2 p,float grain,float dust) {
    float end_x=abs(p.x+8.10)-9.69;
    float span=1.-smoothstep(.0,.55,end_x);
    if(span<.001)return stone;
    float d=abs(p.y)-canal_sites.w;
    float lip=abs(d);
    float level=1.-smoothstep(-.12,.0,d);
    if(level>0.) {
        float stream=textureLod(slate,p*vec2(.09,.47)+vec2(TIME*.042,.13),1.5).g;
        float froth=smoothstep(.346,.458,stream+.137*grain);
        vec3 cool=stone*vec3(.773,.916,.972)+vec3(.015,.029,.033);
        cool+=vec3(.016,.036,.039)*froth;
        // Broad, uneven seams of submerged sleepers follow the wet lanes.
        float course=(p.x-canal_sites.x)*.472;
        float step_x=abs(fract(course)-.5);
        float joint=abs(p.y-.18*sin(floor(course)*5.41));
        float capstone=max((step_x-.426)*2.12,joint-.829);
        float shallow=1.-smoothstep(-.14,.036,capstone);
        cool*=1.-.22*line(capstone,.022)-.39*(1.-smoothstep(.0,.41,lip));
        cool=mix(cool,stone*vec3(.869,.946,.991)+.025,shallow*.74);
        stone=mix(stone,cool,span*level);
    }
    vec3 bronze=vec3(.391,.286,.174)*(.44+grain+.38*dust);
    if(lip<.52) {
        float recess=smoothstep(-.264,-.173,d)*(1.-smoothstep(.132,.241,d));
        float socket=abs(fract((p.x+1.28)*.604)-.5);
        float bolt=line(socket,.041)*line(d-.134,.038);
        vec3 sill=bronze*(.46+.36*smoothstep(-.139,.074,d));
        sill+=bronze*(.75*line(d,.046)+line(d-.216,.024)+.86*bolt);
        stone=mix(stone,sill,span*recess);
    }
    // Capped end wells: the surface water continues through the iron comb,
    // not through a cut-off rectangle on the dry paving.
    if(end_x>-.63 && d<.34) {
        float socket=max(abs(end_x+.014)-.308,d+.147);
        float tooth=abs(fract((p.y+.19)*3.87)-.5);
        float grille=1.-smoothstep(.18,.282,tooth);
        vec3 cap=bronze*(.725-.48*grille);
        stone=mix(stone,cap,1.-smoothstep(-.085,-.028,socket));
        stone*=1.-.33*line(socket-.108,.09);
        stone+=bronze*(.73*line(socket,.046)+.42*line(socket-.185,.024));
    }
    float gate=abs(p.x-canal_sites.x);
    float court=abs(p.x-canal_sites.y);
    float across=min(gate,court);
    // At the dry approaches, a staggered bond and paired grates tie the
    // landings into the bank. Neither relief projects above the walk plane.
    if(across<2.29) {
        float outside=abs(p.y)-canal_sites.z;
        float plank=abs(fract((p.y+.26)*1.56)-.5);
        float mouth=1.-smoothstep(1.27,1.41,across);
        float bridge=(1.-smoothstep(.62,1.02,outside))*mouth;
        vec3 deck=vec3(.299,.272,.248)*(.544+grain+.379*dust);
        deck*=1.-.33*line(plank,.033)-.25*line(across-1.21,.064);
        deck+=bronze*.44*line(plank-.047,.012);
        stone=mix(stone,deck,bridge);
        float hood=max(across-1.50,outside-.87);
        float trim=1.-smoothstep(.0,.128,hood);
        float notch=abs(fract(across*3.71)-.5);
        float cap=1.-smoothstep(.37,.55,abs(outside-1.206));
        stone*=1.-.34*trim*line(across-1.49,.116);
        stone+=bronze*(.64*line(hood,.046)+.47*line(hood-.146,.032));
        float slats=1.-smoothstep(.162,.24,notch);
        stone=mix(stone,bronze*(.84-.56*slats),cap*mouth);
        float post=max(abs(across-1.51),abs(outside-.805));
        if(post<.343) {
            vec3 foot=bronze*(.57+line(post-.16,.035)+line(post-.286,.038));
            stone=mix(stone,foot,1.-smoothstep(.311,.343,post));
        }
    }
    return stone;
}

// Two equal, selectable plates only at the drum gate. Upper double current
// and lower single current can also be distinguished without colour.
vec3 canal_latch(vec3 stone,vec2 p) {
    vec2 q=vec2(p.x-canal_sites.x,abs(p.y)-canal_sites.z);
    float r=length(q);
    if(r>=reach)return stone;
    vec2 a=abs(q);
    vec3 glaze=p.y<0.?vec3(.592,.948,.913):vec3(.987,.841,.539);
    float accent=1.-smoothstep(.44,.84,min(a.x,a.y));
    float brush=line(r-reach+.059,.048)*accent;
    float key=line(a.x+.82*a.y-.69,.056)*(1.-smoothstep(.24,.42,a.y));
    float wave=q.y-.128*cos(q.x*6.77);
    float glyph=p.y<0.?line(abs(wave)-.166,.062):line(wave,.082);
    glyph*=1.-smoothstep(.287,.414,a.x);
    bool focus=guided>.5 && p.y*waypoint.y>0.;
    float pedestal=1.-smoothstep(.62,1.15,r);
    stone*=1.-pedestal*.53;
    // When she stands over the centre, confirmation remains visible past
    // both boots. The world-space footprint never changes size.
    float pressed=focus?touching:0.;
    float grip=pressed*line(r-reach+.159,.029)*(1.-accent);
    float mark=max(max((.78+.19*pressed)*brush,key*.84),max(glyph,grip));
    stone=mix(stone,glaze,mark*(focus?1.:.828));
    return stone+glaze*pedestal*(focus?.12:.064);
}

// One dry bank remains open to the SECOND tide, not to ordinary attacks.
// The clearest cut sits exactly at z * sign = bank_z. No fill crosses it.
vec3 dry_bank(vec3 stone,vec2 p) {
    float d=canal_course*p.y-canal_sites.w;
    if(d<0.)return stone;
    float inlay=1.-smoothstep(.067,.113,d);
    float diffuse=1.-smoothstep(.071,.52,d);
    float flare=abs(fract((p.x-canal_sites.y)/5.35+.5)-.5)*5.35;
    float wing=abs(flare-.406);
    float fret=line(d-.296+.60*wing,.025)*(1.-smoothstep(.31,.37,wing));
    vec3 celadon=vec3(.437,.785,.745);
    float pitch=smoothstep(-20.,-17.,p.x)*(1.-smoothstep(2.,7.4,p.x));
    stone=mix(stone,stone*vec3(.832,1.096,1.09)+vec3(.014,.037,.029),pitch*.84);
    stone+=celadon*(diffuse*.084+fret*.343);
    return mix(stone,celadon,.695*inlay);
}
