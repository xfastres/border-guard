shader_type canvas_item;
render_mode unshaded;
uniform sampler2D folio : source_color, filter_linear, repeat_disable;

// Static bust from Yunlan's own Front page. No capture, animation frame,
// extra viewport, second skeleton or dependency on the old portrait.
const vec4 cell_Ponytail=vec4(98.,8.,115.,245.);
const vec4 cell_TieLong=vec4(223.,8.,65.,235.);
const vec4 cell_Wrap=vec4(703.,8.,160.,165.);
const vec4 cell_SleeveR=vec4(158.,358.,130.,140.);
const vec4 cell_SleeveL=vec4(298.,358.,130.,140.);
const vec4 cell_Collar=vec4(383.,513.,90.,75.);
const vec4 cell_Crown=vec4(623.,513.,90.,70.);
const vec4 cell_Face=vec4(8.,358.,140.,145.);
const vec4 cell_Temple=vec4(103.,513.,60.,120.);
const vec4 cell_TempleFar=vec4(173.,513.,60.,115.);

// p is in medallion design coordinates. Each painted component is sampled
// only inside its own padded atlas cell: rotating a temple cannot pull in
// the pixel of an adjacent sleeve.
vec3 place(vec3 paper, vec4 cell, vec2 p, vec2 at, vec2 size, float angle) {
    float c=cos(angle), s=sin(angle);
    vec2 d=p-at;
    vec2 local=vec2(c*d.x+s*d.y,-s*d.x+c*d.y)/size+.5;
    if (min(local.x,local.y)<0. || max(local.x,local.y)>1.) return paper;
    vec2 offset=clamp(local*cell.zw,vec2(.5),cell.zw-.5);
    vec4 tone=texture(folio,(cell.xy+offset)/1024.);
    return mix(paper,tone.rgb,tone.a);
}

void fragment(){
    vec2 p=UV*200.;
    float depth=length(UV-.5);
    vec3 ink=mix(vec3(.124,.177,.199),vec3(.365,.380,.365),clamp((.76-UV.x)*.8+.34*UV.y,0.,1.));
    ink=place(ink,cell_Ponytail,p,vec2(145.,126.),vec2(103.,233.),-.23);
    ink=place(ink,cell_TieLong,p,vec2(152.,90.),vec2(31.,242.),-.57);
    ink=place(ink,cell_SleeveR,p,vec2(36.,187.),vec2(123.,126.),-.45);
    ink=place(ink,cell_SleeveL,p,vec2(158.,190.),vec2(129.,126.),.47);
    ink=place(ink,cell_Wrap,p,vec2(88.,184.),vec2(92.,118.),-.085);
    ink=place(ink,cell_Collar,p,vec2(92.,147.),vec2(80.,68.),-.04);
    ink=place(ink,cell_Crown,p,vec2(103.,38.),vec2(82.,70.),-.09);
    ink=place(ink,cell_Face,p,vec2(89.,99.),vec2(131.,134.),-.12);
    ink=place(ink,cell_TempleFar,p,vec2(39.,119.),vec2(31.,117.),.20);
    ink=place(ink,cell_Temple,p,vec2(139.,133.),vec2(39.,126.),.08);
    COLOR=vec4(ink,1.-smoothstep(.452,.469,depth));
}
