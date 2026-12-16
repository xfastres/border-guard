shader_type spatial;
render_mode unshaded,cull_disabled,depth_draw_never;
uniform float radius;
uniform float chapter=0.;
uniform float progress=0.;
uniform float contested=0.;
varying vec2 plate;

void vertex(){plate=VERTEX.xz/radius;}

float stroke(vec2 p,vec2 a,vec2 b,float width){
    vec2 d=b-a;
    vec2 near_pt=a+clamp(dot(p-a,d)/dot(d,d),0.,1.)*d;
    return 1.-smoothstep(width-.018,width+.025,length(p-near_pt));
}

// A hanging lamp, bronze seal and folded writ, not a second combat target.
float token(vec2 q){
    vec2 p=vec2(abs(q.x),q.y);
    float ink;
    if(chapter<.5){
        ink=stroke(p,vec2(.0,-.94),vec2(.0,-.62),.071);
        ink=max(ink,stroke(p,vec2(.0,-.62),vec2(.47,-.62),.071));
        ink=max(ink,stroke(p,vec2(.38,-.57),vec2(.57,-.19),.078));
        ink=max(ink,stroke(p,vec2(.57,-.19),vec2(.38,.39),.081));
        ink=max(ink,stroke(p,vec2(0.,.43),vec2(.407,.43),.077));
        ink=max(ink,stroke(p,vec2(0.,.54),vec2(.083,.91),.079));
        ink=max(ink,stroke(p,vec2(.0,-.335),vec2(.0,.125),.111));
    }else if(chapter<1.5){
        ink=stroke(p,vec2(.0,-.81),vec2(.19,-.626),.082);
        ink=max(ink,stroke(p,vec2(.0,-.52),vec2(.58,-.52),.086));
        ink=max(ink,stroke(p,vec2(.58,-.52),vec2(.58,.62),.099));
        ink=max(ink,stroke(p,vec2(.58,.62),vec2(0.,.62),.083));
        ink=max(ink,stroke(p,vec2(.30,-.26),vec2(.30,.255),.068));
        ink=max(ink,stroke(q,vec2(-.28,-.04),vec2(.13,-.04),.078));
        ink=max(ink,stroke(p,vec2(.0,.09),vec2(.0,.36),.077));
    }else{
        ink=stroke(p,vec2(.0,-.76),vec2(.43,-.76),.076);
        ink=max(ink,stroke(p,vec2(.43,-.76),vec2(.43,.70),.083));
        ink=max(ink,stroke(p,vec2(.43,.70),vec2(.0,.47),.077));
        ink=max(ink,stroke(q,vec2(-.21,-.40),vec2(.19,-.20),.064));
        ink=max(ink,stroke(q,vec2(.21,-.02),vec2(-.18,.21),.070));
        ink=max(ink,stroke(q,vec2(-.48,.45),vec2(-.66,.89),.081));
    }
    return ink;
}

void fragment(){
    float d=length(plate);
    if(d>1.)discard;
    vec2 a=abs(plate);
    float tangent=min(a.x,a.y);
    float seal=0.;
    if(d<.31) {
        vec2 calligraphy=plate*3.62;
        calligraphy.x+=.071*calligraphy.y+.024*sin(4.3*calligraphy.y+.42);
        seal=token(calligraphy);
    }
    // Four open ivory clasps show the fixed reach. On dispute they become
    // short doubled bars; retaining a silhouette difference helps without
    // colour. Only the two lozenges move, never the actual boundary.
    float clasp=(1.-smoothstep(.399,.516,tangent))*smoothstep(.065,.14,tangent);
    float track=1.-smoothstep(.013,.031,abs(d-.967));
    float double_bar=1.-smoothstep(.006,.024,abs(d-.907));
    float split=mix(1.,smoothstep(.035,.094,abs(tangent-.276)),contested);
    float brace=(track+.67*contested*double_bar)*clasp*split;
    float tooth=abs(d-.955)+1.12*tangent;
    float stud=1.-smoothstep(.047,.079,tooth);
    float at=mix(.788,.438,progress);
    float drop=abs(a.y-at)*.748+a.x*1.23;
    float nib=1.-smoothstep(.037,.062,drop);
    float brace_cut=(1.-smoothstep(.036,.082,abs(a.x-.799)))*(1.-smoothstep(.009,.033,a.y));
    nib=max(nib,brace_cut*.84);
    // The two gold threads advance from the lower edge in lockstep with
    // occupation. No TIME animation and no expanding, hostile-looking fill.
    float phase=acos(clamp(plate.y/max(d,.001),-1.,1.))/PI;
    // The clasps occupy only the middle 68% of a semicircle. Map that
    // visible length to the full occupation interval, with no dead start.
    float acquired=1.-smoothstep(progress-.012,progress+.012,(phase-.161)/.678);
    float yarn=(1.-smoothstep(.009,.026,abs(d-.837)))*smoothstep(.32,.46,a.x);
    yarn*=1.-.73*(1.-smoothstep(.026,.078,a.y));
    float trace=acquired*yarn*smoothstep(0.,.033,progress);
    vec3 snow=mix(vec3(.801,.933,.924),vec3(.986,.732,.325),contested);
    vec3 gold=vec3(.977,.844,.52);
    float rim=max(clamp(brace,0.,1.)*.68,stud);
    vec3 mark=mix(snow,gold,max(trace,stud));
    mark=mix(mark,vec3(.762,.915,.905),seal);
    // An interrupted amber rail and a pale glyph remain distinct even
    // through the warm, low-alpha fill of a committed danger footprint.
    float stroke_alpha=max(max(.79*seal,.917*trace),max(.824*nib,.82*rim));
    float wash=.029+.26*(1.-smoothstep(.0,.395,d))+.154*smoothstep(.87,.982,d);
    // Preserve the floor grain and keep enough value contrast on snow.
    float alpha=max(wash,.865*stroke_alpha);
    ALBEDO=mix(vec3(.039,.089,.107),mark,.865*stroke_alpha/max(.01,alpha));
    ALPHA=alpha*(1.-smoothstep(.986,1.,d));
}
