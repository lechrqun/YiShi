// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Screen coordinates in units of picture height. A fixed lens looks along +Z.
// The wet blade is intersected in object space; only the ornamental fittings
// and the engraving at the forte use the painted, orthogonal material sheet.
cbuffer Camera:register(b0){
    float2 size;float phase;float seconds;
    float fade;float pinX;float azimuth;float powang;
    float scale;float aspect;float bank;float speed;
    float surface;float pinY;float pitch;float station;
    float4 plate;
    float2 eye;float dropY;float contact;
};
Texture2D<float4> scenery:register(t0);
Texture2D<float4> fitting:register(t1);
Texture2D<float4> randomField:register(t2);
Texture2D<float4> storm:register(t3);
Texture2D<float4> impact:register(t4);
Texture2D<float4> crown:register(t5);
Texture2D<float4> gap:register(t6);
Texture2D<float4> coat:register(t7);
Texture2D<float4> spine:register(t8);
Texture2D<float4> claw:register(t9);
Texture2D<float4> anatomy:register(t10);
SamplerState repeatSampler:register(s0);
SamplerState clampSampler:register(s1);
RWTexture2D<uint> layer:register(u0);
static const float focus=1.32;
static const float skimX=.172;
static const float drawX=.842;
static const float launch=.082;
static const float3 lampBlack=float3(.026,.024,.027);
static const float3 gold=float3(1.,.91,.716);
static const float3 paper=float3(.989,.963,.911);
static const float3 cinnabar=float3(.834,.138,.068);
static const float3 daylight=float3(.928,.993,1.);
static const float3 depths=float3(.025,.068,.083);
float G(float a,float b,float t){float x=saturate((t-a)/(b-a));return x*x*(3.-2.*x);}
float sq(float x){return x*x;}
float bell(float x,float s){return exp2(-sq(x/max(s,1.e-6)));}
float2 rotate(float2 p,float t){float c=cos(t),s=sin(t);return float2(c*p.x-s*p.y,s*p.x+c*p.y);}
float n(float2 p){return randomField.SampleLevel(repeatSampler,(p+.5)/256.,0).r;}
float fb(float2 p){
    float v=.515*n(p);
    p=rotate(p,.628)*2.16+16.8;v+=.268*n(p);
    p=rotate(p,.617)*2.17+10.29;v+=.142*n(p);
    p=rotate(p,.64)*2.14+28.619;v+=.075*n(p);
    return v;
}
float2 tipPosition(){
    return (float2(pinX,pinY)+float2(cos(azimuth),sin(azimuth))*station*scale*cos(pitch))/(1.+station*scale*sin(pitch)/focus);
}
float2 lair(float2 uv){return float2(plate.x,.636*(1.-plate.w))+uv*plate.zw;}
float3 view(float2 uv){return scenery.SampleLevel(clampSampler,plate.xy+uv*plate.zw,0).rgb;}
float2 norm(float2 uv){return (uv-.5)*float2(aspect,1.);}
float3 over(float3 bg,float4 ink){return bg*(1.-ink.a)+ink.rgb;}
float Y(float3 rgb){return dot(rgb,float3(.248,.644,.108));}
float2 along(){return float2(cos(azimuth),sin(azimuth));}
struct Line {float2 tip,x,y;float span;};
Line aim(){
    Line a;a.tip=tipPosition();
    float2 d=scale*(-along()*cos(pitch)+a.tip*sin(pitch)/focus)/max(.03,1.-scale*sin(pitch)/focus);
    a.span=length(d);a.x=d/a.span;a.y=float2(-a.x.y,a.x.x);return a;
}
float2 weapon(Line a,float2 p){
    float2 v=(p-a.tip)/a.span;
    return float2(dot(v,a.x),dot(v,a.y));
}
// Area filter on the hilt. The open circular guard is a recess in the metal
// and the central suspension hole stays transparent.
float4 hardware(float2 p,float px,float sheen,bool heavy){
    float2 tc=float2(2131.+1652.*p.x,(heavy?540.4:184.5)+1652.*p.y);
    float2 inv=1./float2(2172.,724.);
    float2 a=inv*(.21*max(1.,px*1652.));
    float2 b=float2(a.x,-a.y);
    tc*=inv;
    float4 c=(fitting.SampleLevel(clampSampler,tc+a,0)+fitting.SampleLevel(clampSampler,tc-a,0)
             +fitting.SampleLevel(clampSampler,tc+b,0)+fitting.SampleLevel(clampSampler,tc-b,0))*.25;
    float f=smoothstep(.07,.88,c.a);
    c.rgb*=f/max(.0001,c.a);
    c.a=f;
    float l=Y(c.rgb);
    float3 shine=heavy?float3(1.,.687,.318):float3(.92,1.,.972);
    float edge=G(.19,.79,l)*(.225+.32*sheen+.16*G(.0,-.02,p.y));
    c.rgb*=heavy?float3(.87,.776,.688):float3(.842,.923,.93);
    c.rgb+=edge*shine*c.a;
    return c;
}
// Perspective ray against a double bevel with a varying width and a short
// acutely ground point. Distances are in blade lengths, tip at x = 0.
float4 sword(float2 q,float grain,bool heavy){
    float2 xy=along();
    float3 X=float3(xy*cos(pitch),sin(pitch));
    float3 Y0=float3(-xy.y,xy.x,0);
    float3 W=Y0*cos(bank)+cross(X,Y0)*sin(bank);
    float3 Z=cross(X,W);
    float3x3 M=float3x3(X,W,Z);
    float3 C=-mul(M,float3(pinX,pinY,focus)/scale)-float3(station,0,0);
    float3 dir=mul(M,float3(q,focus));
    if(dir.z<=.015)return 0;
    float t=-C.z/dir.z;
    if(t<=.002)return 0;
    float2 st=C.xy+t*dir.xy;
    float px=t/size.y;
    if(st.x< -1.31 || st.x>.011 || abs(st.y)>.111)return 0;
    float pulse=heavy?(-1.21+1.338*G(.431,.703,phase)):(-1.218+1.237*G(.357,.494,phase));
    float gaze=bell(st.x+.37*st.y-pulse,.069);
    float4 trim=0;
    [branch] if(st.x<-.823){
        // Cover the grip as a polished cylinder and the relief at its crest
        // as a second plane, slightly higher than the sword's medial ridge.
        float r=heavy?.0214:.015;
        float dome=sqrt(max(0.,r*r-st.y*st.y));
        float relief=st.x< -1.028?.002+.78*dome:.009;
        float h=G(-.897,-.981,st.x)*relief;
        float2 local=st-dir.xy*h/dir.z;
        if(local.x< -1.265 || abs(local.y)>.093)return 0;
        trim=hardware(local,px,gaze,heavy);
        trim.rgb*=1.-G(-1.022,-1.065,local.x)*G(.004,.022,local.y)*.36;
        if(local.x<-.968)return trim;
    }
    if(abs(st.y)>(heavy?.049:.034))return 0;
    float head=heavy?.468:.166;
    float base=heavy?.0328:.0106;
    float taper=heavy?.0011:.0071;
    float bevel=heavy?.169:.247;
    float width=min(base-taper*st.x,-head*st.x);
    // The ridge projects a little forward in perspective, which lets the
    // two faces have different visible areas during the axial roll.
    float side=st.y-dir.y/dir.z*bevel*width>0.?1.:-1.;
    float k=base-taper*st.x< -head*st.x?taper:head;
    float tp=t+bevel*(side*st.y-width)/max(.065,dir.z-bevel*(side*dir.y+k*dir.x));
    float2 p=C.xy+dir.xy*tp;
    width=min(base-taper*p.x,-head*p.x);
    float d=width-abs(p.y);
    float aa=max(.00009,px*.85);
    float cover=G(-aa,aa,d)*G(-1.004,-.994,p.x);
    if(cover<.001)return 0;
    float rel=abs(p.y)/max(width,aa);
    float bevelProx=G(.775,.829,rel);
    float3 N=normalize(-Z+side*W*lerp(bevel,.538,bevelProx)+X*bevel*k);
    float3 V=normalize(float3(q,focus));
    float3 R=reflect(V,N);
    float2 sky=.5+float2(.389*R.x,.503*R.y);
    sky.y=lerp(sky.y,1.-sky.y,G(-aa*1.2,aa*1.2,p.y));
    float3 env=view(sky);
    float3 shade=storm.SampleLevel(clampSampler,heavy?lair(sky):plate.xy+plate.zw*sky,0).rgb;
    env=lerp(env,shade,heavy?.516:.168);
    float scratch=n(float2(p.x*21.,p.y*4814.+5.1));
    float variation=G(.256,.72,fb(p*float2(19.,126.))+.275*scratch);
    float rim=G(-1.,-.902,p.x)*G(.0021,.00012,d);
    float lengthwise=fb(p*float2(8.15,547.)+13.);
    float stroke=n(p*float2(23.,2507.));
    float facet=G(-1.05*aa,1.05*aa,p.y);
    float ridge=bell(p.y,aa*.65+.00047);
    float hilite=bell(p.x+.71*p.y-pulse,.0115)+.52*gaze;
    float slant=G(.014,-.009,p.x+.047*sin(p.y*57.)-pulse);
    float3 col;
    if(!heavy){
        float3 iron=lerp(float3(.095,.199,.227),float3(.85,.956,.95),.107+.834*Y(env));
        float3 cold=lerp(float3(.711,.785,.81),float3(.079,.183,.207),facet);
        // Sharp bands of reflected light coexist with quiet areas of ink.
        col=lerp(iron,cold,.41)+.084*(variation-.533);
        col+=daylight*(.128*slant+.046*grain+.128*(lengthwise-.5)+.058*(stroke-.5));
        col=lerp(col,lerp(daylight,env,.257),bevelProx*.894);
        col=lerp(col,float3(.05,.184,.21),ridge*.8);
        col+=daylight*.555*bell(p.y+.00108,.00046+aa*.346);
        col=lerp(col,daylight,.91*rim);
        col*=1.-.15*G(.63,.31,abs(p.x+.332))*G(.4,.12,facet);
        col+=daylight*hilite*(.169+.61*bevelProx);
    }else{
        float mark=G(.64,.694,lengthwise+.093*stroke);
        float3 flat=lampBlack+.143*env+.055*variation;
        col=lerp(flat,.25*flat,facet)+(.094*mark+.034*grain+.129*(lengthwise-.5)+.049*(stroke-.5));
        float3 edge=lerp(float3(.247,.244,.211),paper,.53+.39*sin(p.x*18.744+17.*bank));
        col=lerp(col,edge,bevelProx);
        col=lerp(col,lampBlack,bell(rel-.793,.016)*.61);
        float wire=bell(p.y,.000966+aa*.72)*G(-.003,-.045,p.x);
        float etch=fb(p*float2(9.84,782.116)+9.);
        float wash=G(.34,.828,etch+.147*stroke);
        col+=float3(.851,.093,.027)*wire*(.316+.498*wash+.672*gaze);
        col+=gold*bell(abs(p.y)-.00234,.00038+aa*.22)*wash*.457;
        float hidden=Y(coat.SampleLevel(clampSampler,float2(frac((-p.x-.042)*2.64)*.779+.111,.308+.568*rel),0).rgb);
        col+=float3(.101,.081,.069)*G(.159,.684,hidden)*G(.821,.678,rel)*G(.033,.143,-p.x);
        col+=gold*rim*(.33+.184*stroke);
        col+=gold*hilite*(.109+.441*bevelProx);
        // The dragon's scales settle into the blade as an inlaid design.
        if(phase>.46 && rel<.828){
            float sink=G(.453,.703,phase);
            float transfer=G(-.067,.072,-p.x-1.074+1.071*sink);
            float u=frac((-p.x-.042)*2.64);
            float v=.308+.568*rel;
            float detail=Y(coat.SampleLevel(clampSampler,float2(.111+.779*u,v),0).rgb);
            float ridge=G(.219,.681,detail);
            float3 brass=lerp(float3(.132,.063,.043),float3(.907,.627,.266),ridge);
            float wires=bell(rel-.701,.034)+.774*bell(rel-.203,.054);
            float ornament=G(.02,.151,rel)*G(.813,.76,rel)*G(.04,.119,-p.x);
            col=lerp(col,brass,transfer*ornament*(.098+.416*ridge));
            col+=gold*transfer*(wires*.107+ridge*hilite*.209);
            if(p.x>-.218 && p.x<-.062){
                float2 pos=float2((-p.x-.067)/.158,(p.y+.002)/.077+.573);
                float4 face=crown.SampleLevel(clampSampler,pos,0);
                float etched=Y(face.rgb)/max(.02,face.a);
                float light=G(.096,.643,etched);
                float3 inlay=lerp(float3(.147,.049,.023),float3(1.,.692,.264),light);
                col=lerp(col,inlay,face.a*G(.641,.68,phase));
            }
        }
    }
    if(p.x<-.831){
        float ornament=G(-.835,-.93,p.x)*trim.a;
        col=lerp(col,trim.rgb,ornament*.954);
    }
    // A brushed contour at the edges has an antialiased physical width.
    col=lerp(col,lampBlack,.846*G(aa*1.37,.0,d));
    return float4(saturate(col)*cover,cover);
}
// Water leaves the pool in one arc. Keep the launch disturbance on the
// surface after the stream has pinched off; do not attach it to the hilt.
float sdLine(float2 p,float2 a,float2 b,float r,float s){
    float2 v=b-a;
    float u=saturate(dot(v,p-a)/max(.0000001,dot(v,v)));
    return length(p-a-u*v)-lerp(r,s,u);
}
float smoothJoin(float a,float b,float r){return min(a,b)-.25*r*sq(saturate(1.-abs(a-b)/r));}
// Shadows, rain and reflected light are drawn in different focal planes.
float rainfall(float2 q,float time,float density){
    float2 a=rotate(q,-.247);
    float column=floor(a.x*density);
    float strength=n(float2(column,32.));
    float length=.044+.074*strength;
    float y=frac(a.y*.658+strength*121.-time*(.514+.721*n(float2(1.,column))));
    float x=frac(a.x*density);
    float w=.042+.029*n(float2(64.,column));
    float sliver=G(length,.001,abs(y-.5))*G(w,.01,abs(x-.5));
    return sliver*G(.42,.91,strength);
}
float3 nearLake(float2 uv,float grain,float fog){
    float2 t=float2(eye.x,plate.y)+uv*plate.zw;
    float3 grove=storm.SampleLevel(clampSampler,t,0).rgb;
    float2 v=norm(uv);
    float rain=rainfall(v+float2(.012,.091),seconds,34.);
    float small=rainfall(v+float2(.826,.482),.755*seconds,79.);
    float light=bell(uv.y-.637,.237)*(.12+.849*fog);
    float3 resolved=grove*float3(.86,.951,1.016);
    resolved+=daylight*(.081*light+.149*rain+.083*small);
    return resolved;
}
// A finite-depth wave passes the viewer. Wave fronts are evaluated in the
// surface plane (perspective division) rather than concentric screen ellipses.
float3 rippledLake(float3 scene,float2 uv,float grain,float sway){
    if(uv.y<.655)return scene;
    float t=phase-contact;
    float horizon=(.669-plate.y)/plate.w;
    float wet=G(horizon+.001,horizon+.061,uv.y);
    float depth=(surface-horizon)/max(.026,uv.y-horizon);
    float2 v=float2((uv.x-skimX)*aspect,uv.y-surface);
    float2 p=v*float2(depth,4.63*depth);
    float d=length(p);
    float soft=n(p*float2(13.1,23.)+float2(.17,-.488)*seconds)-.5;
    float nick=n(p*float2(328.,76.)+12.4)-.5;
    float a=d+.015*soft+.0067*nick;
    float age=max(0.,t);
    float wake=.016+.981*sqrt(age);
    float r=a-wake;
    float ring=bell(r,.008+.008*age)-.731*bell(r-.013,.014)+.41*bell(r+.058,.019);
    float ripple=sin(103.*r+19.*age)*G(-.395,-.06,r)*G(.02,-.129,r);
    float kick=ring+.34*ripple+bell(a,.043)*bell(t,.045);
    float level=G(.003,.059,t)*G(.402,.179,t);
    float offset=level*kick*(.052+.027*soft);
    float wave=n(float2(uv.x*24.,uv.y*381.+sway)-seconds*.471)-.5;
    float2 reflected=uv+float2(.27*wave,.49+.2*soft)*offset;
    float3 c=view(reflected+float2(.00192*wave,.00362*wave));
    float shine=G(.33,.9,ring-.52*nick);
    c+=level*(daylight*shine*.474+(.146+.205*grain)*kick);
    c+=.044*wave;
    return lerp(scene,c,wet);
}
// The initial splash is small on purpose. A handful of irregular arcs,
// a low liquid rim and a refracted reflection replace a solid crown.
float3 jet(float3 col,float2 uv,float age,float grain,float source){
    float2 v=float2((uv.x-source)*aspect,surface-uv.y);
    if(age<=-.002 || age>.253 || abs(v.x)>.489 || abs(v.y)>.284)return col;
    float t=max(0.,age);
    float aa=1.07/size.y;
    float dotWidth=.0034;
    float crest=.068*saturate(1.-sq((t-.095)/.088));
    float2 e=float2(.016*(1.-cos(18.*t)),crest);
    float h=saturate(v.y/max(.0001,crest));
    float tube=.035*pow(1.-h,3.1)+.003;
    float dx=v.x-(e.x*h+.0072*sin(3.*h));
    float plinth=max(abs(dx)-tube,max(v.y-crest,-v.y-.002));
    float seed=smoothJoin(plinth,length((v-e)*float2(1.,.76))-.006,.004);
    float water=G(aa,-aa,seed);
    float weight=G(-.003,.033,t)*G(.196,.109,t);
    float scatter=0;
    [unroll] for(int i=0;i<12;i++){
        float u=(i+.18)*.591;
        float s=frac(7.95*u);
        float a=max(0.,t-.026*s);
        float2 velocity=float2((i%2==0?-1.:1.)*(.37+1.23*s),.679+1.42*frac(.853*u));
        float2 path=velocity*a-float2(0.,9.92*a*a);
        float2 tangent=velocity-float2(0.,19.84*a);
        float2 b=v-path;
        float d=sdLine(b,float2(0.,0.),-tangent*(.0046+.002*s),.0014+.002*frac(5.68*u),.00049);
        scatter+=G(aa,-aa,d)*G(-.001,.011,v.y)*G(.242,.089,a);
    }
    float rip=.027+.766*sqrt(t);
    float dist=length(v*float2(1.,5.44))+.006*(grain-.5);
    float rim=bell(dist-rip,.006)*G(.23,.081,t);
    float dash=n(float2(v.x*149.,v.y*89.));
    float edge=G(-.0019,.0004,seed)*weight;
    col=lerp(col,col*.733+.048*daylight,water*weight);
    col+=daylight*(rim*dash*.58+water*edge*.58+scatter*.71);
    float base=bell(v.y,.007)*bell(v.x,.174)*bell(t-.059,.056);
    col+=daylight*.343*base*(.16+.831*dash);
    return col;
}

// A sheet of moving water straightens under tension as it takes the edge.
// Coordinates are measured from the foremost point of the steel. Cross
// sections are elliptical, with a second, thinner stream folding over them.
float waterFront(){return 1.573*G(.214,.417,phase)-.042;}
float waterT(float x){return saturate(x*.724+.05);}
float travel(){return saturate((phase-launch)/(contact-launch));}
float heightAt(float u){
    float flight=pow(max(0.,sin(3.14159265*saturate(u))),1.41);
    return surface-.318*flight-.009*G(.4,.944,u);
}
// Trace the path actually traversed by the leading point. Until the neck
// pinches off its far end stays in contact with the same point of the lake.
float lengthX(){return aim().span*aim().x.x;}
float tailDistance(){return max(.0001,((drawX-.5)*aspect-pinX)/lengthX());}
float centreline(float x,float load){
    Line a=aim();
    float length=a.span*a.x.x;
    float fraction=saturate(x/max(.01,tailDistance()));
    float old=travel()*(1.-fraction);
    float arc=heightAt(old);
    float y=arc-.5-pinY-x*a.span*a.x.y;
    float delay=G(.206,.143,phase);
    float blend=G(.006,.309,x-waterFront());
    float shape=G(.349,.253,phase)*lerp(1.,blend,G(.188,.224,phase));
    float dev=.015*sin(13.66*x+phase*17.849)+.0061*cos(22.1*x-42.74*phase);
    return y*shape/max(.08,length)+dev*blend*(1.-.71*load)*G(.002,.256,x)*(1.-.779*delay);
}
float3 wet(float3 under,float2 uv,float2 b,Line a,float3 normal,float z,float film,float streak,float fog){
    float3 ray=normalize(float3(norm(uv),focus));
    float3 N=float3(a.x*normal.x+a.y*normal.y,normal.z);
    float3 refl=reflect(ray,N);
    float3 refr=refract(ray,N,1./1.333);
    float fres=.021+.979*pow(saturate(1.+dot(ray,N)),4.2);
    float2 offset=(refr.xy-ray.xy)*(.072+.14*z);
    float2 samplePos=uv+offset/float2(aspect,1.);
    float3 through=storm.SampleLevel(clampSampler,float2(eye.x,plate.y)+samplePos*plate.zw,0).rgb;
    float3 air=storm.SampleLevel(clampSampler,float2(.51,.487)+float2(.53,-.518)*refl.xy,0).rgb;
    float3 sun=view(float2(.312,.44)+refl.xy*float2(.417,-.366));
    float key=G(-.231,.258,-refl.y+.245*refl.x);
    float3 sky=lerp(.75*air,sun,.24+.575*key);
    float3 deep=lerp(through,depths,.406)+float3(.003,.036,.049)*z;
    float3 wash=lerp(under,deep,.419+.569*z);
    float bend=bell(normal.y+.325+.117*streak,.141)+.5*bell(normal.y-.662,.217);
    wash=lerp(wash,sky,.111+.427*fres+.189*(1.-z)+.178*bend);
    float stria=G(.711,.719,streak+.17*fog)*bell(normal.y-.368,.243);
    float low=G(.943,.991,dot(N,normalize(float3(.456,.701,-.472))));
    float high=G(.87,.984,dot(N,normalize(float3(-.402,-.72,-.565))));
    float beam=bell(dot(refl,normalize(float3(-.112,-.944,-.38)))-.991,.126);
    wash+=daylight*(.049*bend+.154*stria+.439*high+.397*low+.328*beam+.278*fres);
    return lerp(wash,sky*.982+.16*daylight,saturate(film*.19));
}
float3 current(float3 base,float2 uv,float2 b,Line a,float noise,float grain,float boundary,float lane){
    float s=b.x;
    float tighten=G(.148,.398,phase);
    float feed=G(.079,.121,phase)*G(.426,.366,phase);
    if(s<-.043 || s>1.748 || abs(b.y)>1.626 || feed<.001)return base;
    float cone=G(-.006,.21,s);
    float u=waterT(s);
    float2 drift=float2(s*8.27+17.624*phase,b.y*16.34+1.98*phase);
    float surge=fb(drift);
    float foam=fb(float2(1.733*drift.x,1.86*drift.y));
    float tension=saturate(.235+.749*G(boundary-.145,boundary+.274,s));
    float h=centreline(s,tighten);
    float side=lane==0.?0.:(lane<0.?-1.43:1.68);
    float fan=G(.0,.127,s-boundary)*side*(.046+.084*u+.039*sin(10.276*s+side*1.896+phase*22.96));
    float flow=G(.115,.424,s)*(.587+.417*sin(s*5.14+lane*1.913+phase*17.2));
    float ripple=.073*(surge-.5)+.019*(foam-.485);
    h+=cone*tension*(ripple*G(.0,.151,s-boundary)+side*.024*(foam-.48)+fan*flow);
    float y=b.y-h;
    float depth=tailDistance();
    float pinch=G(.272,.368,phase);
    float available=lerp(depth,1.52,pinch);
    float neck=G(.094,.028,abs(s-depth));
    float root=G(depth+.037,depth-.012,s);
    float width=.0198+.0518*cone+.0137*u;
    width*=.619+.381*G(.082,.184,phase);
    width*=1.+neck*G(.286,.092,phase)*.881;
    width*=1.-.66*neck*bell(phase-.288,.034);
    width*=G(-.009,.048,s)*(1.+.09*sin(s*16.76+18.73*phase)+.43*(surge-.515));
    width*=lane==0.?1.:(.022+.236*flow)*G(.16,.334,s);
    width*=tension*(1.-.67*G(available-.15,available,s)*pinch);
    float aa=1.15/(a.span*size.y);
    float edge=abs(y)-width;
    if(edge>.009 || width<.00021)return base;
    float across=y/max(width,.0005);
    float2 fiber=float2(7.85*s+phase*21.73,across*5.38+phase*3.14);
    float streak=fb(fiber);
    float hair=fb(fiber*float2(1.28,3.71)+7.33);
    float wave=.064*(streak-.465)+.033*(hair-.5);
    float v=across+wave;
    float z=sqrt(saturate(1.-v*v));
    float slope=(centreline(s+.008,tighten)-centreline(s-.008,tighten))*62.5;
    float3 surfaceN=normalize(float3(-slope*v+(surge-.481)*.64+.366*wave,v+.127*(foam-.501),-max(.055,z)));
    float3 color=wet(base,uv,b,a,surfaceN,z,lane,streak,noise);
    float curl=G(.342,.691,streak+.215*grain)*G(.521,.892,hair+.19*grain);
    float wall=bell(abs(v)-.82,.132)+.63*bell(v+.321,.096);
    float caustic=G(.64,.83,hair+.183*streak)*wall;
    float rim=bell(edge+.00211,.00159+aa*.51);
    color+=daylight*(.368*caustic+.514*rim*(.16+.884*streak)+.572*curl*wall);
    color=lerp(color,depths,.493*bell(abs(v)-.712,.037));
    float alive=G(boundary-.153,boundary+.041,s)*G(available+.039,available-.047,s);
    alive*=G(surface+.016,surface-.002,uv.y);
    alive*=lerp(root,1.,pinch);
    color-=.487*max(color-.718,0.);
    float body=G(aa,-aa,edge)*feed*alive;
    return lerp(base,saturate(color),body);
}
// The small beads share the stream velocity up to separation. Only two
// or three crests can break at any one time, and none becomes a spark.
float3 looseWater(float3 base,float2 uv,float2 b,Line a,float grain){
    if(b.x<.025 || b.x>1.46 || abs(b.y)>.446 || phase<.122 || phase>.479)return base;
    float j=floor(b.x*8.);
    float h=n(float2(43.74,j*11.1));
    float age=saturate((phase-.162-.084*h)/.234);
    float s=(j+.789-.451*age)/8.;
    float k=h>.5?1.:-1.;
    float y=centreline(s,G(.148,.398,phase))+k*(.019+.79*age*(1.-age))*(.6+.527*h);
    y+=.133*age*age;
    float live=G(.0,.16,age)*G(1.,.701,age)*G(.04,.654,s)*G(tailDistance()+.18,tailDistance(),s);
    float rad=(.0031+.0083*h)*live;
    float2 v=(b-float2(s,y))*float2(.761,1.);
    if(length(v)>rad+.002 || rad<.00047)return base;
    float aa=.978/(size.y*a.span);
    float mask=G(aa,-aa,length(v)-rad);
    float3 cr=normalize(float3(v,-sqrt(max(.0000001,rad*rad-dot(v,v)))));
    float3 glass=wet(base,uv,b,a,cr,-cr.z,.3,.6,grain);
    return lerp(base,saturate(glass+.18*daylight),mask);
}
float3 spring(float3 c,float2 q,float2 uv,float grain,float fog){
    Line a=aim();
    float2 b=weapon(a,q);
    float dx=(q.x-a.tip.x)/(a.span*a.x.x);
    float dy=(q.y-a.tip.y-dx*a.span*a.x.y)/(a.span*a.x.x);
    float2 sheet=float2(dx,dy);
    if(phase<.079 || dx<-.197 || dx>1.88)return c;
    float fill=waterFront();
    float flow=fb(b*float2(14.9,26.4)+float2(16.3*phase,.874*phase));
    float mark=fill+.101*(flow-.472)+.014*(grain-.506);
    [branch]if(phase<.42){
        c=current(c,uv,sheet,a,fog,grain,mark,-1.);
        c=current(c,uv,sheet,a,fog,grain,mark,0.);
        c=current(c,uv,sheet,a,fog,grain,mark,1.);
        c=looseWater(c,uv,sheet,a,grain);
    }
    float4 steel=sword(q,grain,false);
    float emerged=G(-.072,.012,mark-b.x)*G(.211,.248,phase);
    float gleam=bell(b.x-mark,.061)*bell(b.y,.034)*G(.211,.257,phase);
    steel.rgb+=steel.a*daylight*(.367*gleam);
    c=over(c,steel*emerged);
    c+=daylight*gleam*(.096+.231*flow);
    float tip=bell(length(b),.0147)+.624*bell(b.x,.084)*bell(b.y,.00154);
    c+=daylight*tip*G(.238,.357,phase)*G(.603,.49,phase)*(.604-.293*G(.432,.477,phase));
    return c;
}
// The drops and the near leaves occupy different depth planes. The moving
// metal loses its outline behind the dark leaves, then picks up a narrow rim
// of light reflected by the wet surfaces. A faint wake follows the first draw.
float3 bambooDepth(float3 color,float3 base,float2 uv,float2 q,float grain){
    float2 coord=float2(eye.x,plate.y)+plate.zw*uv;
    float3 grove=storm.SampleLevel(clampSampler,coord,0).rgb;
    float leaf=G(.686,.782,coord.x)*G(.695,.548,coord.y)*G(.24,.117,Y(grove));
    float2 pin=tipPosition();
    float2 toGuard=normalize(-along()*cos(pitch)+pin*sin(pitch)/focus);
    float2 rel=q-pin;
    float depth=dot(rel,toGuard);
    float dist=dot(rel,float2(-toGuard.y,toGuard.x));
    float reflected=bell(dist,.036)*G(-.118,.055,depth)*G(1.82,.655,depth);
    float spec=G(.067,.234,Y(grove))*G(.29,.139,Y(grove));
    float3 near=base+daylight*spec*reflected*.322;
    return lerp(color,near,leaf);
}

// The wake is a shallow V in the plane of the water. It remains where the
// tip has already passed, with the oldest part relaxing first.
float3 skating(float3 c,float2 uv,float grain){
    float t=phase-contact;
    if(t<-.112 || t>.239 || uv.y<surface-.192)return c;
    float2 v=float2((uv.x-.5)*aspect-pinX,uv.y-surface);
    float dist=(uv.x-skimX)*aspect;
    float travel=G(-.083,.017,t)*G(.171,.064,t);
    float speed=G(-.063,.003,t);
    float height=v.y;
    float age=t+.187*dist;
    float crest=G(-.107,.021,v.x)*G(.485,-.157,dist)*G(-.028,.01,age)*G(.247,.051,age);
    float spray=n(float2(dist*38.72+3.13*phase,height*69.71))-.5;
    float thick=G(.021,.078,age)*G(.2,.09,age);
    float arc=abs(height-.006)-(.028+.43*age)*thick;
    float V=bell(arc+.0037*spray,.0032)*(.533+.69*spray);
    float ripple=bell(height-.012+.004*spray,.009)+.6*bell(arc-.012,.006);
    float sheet=G(-.101,.086,v.x)*G(.551,.071,v.x)*travel;
    float y=height+.086*sheet*(.41+.43*sin(v.x*9.-phase*39.))+.015*sheet*spray;
    float dash=G(-.017,.056,spray)*bell(y,.0056);
    float seam=G(.09,-.013,abs(v.y))*bell(v.y-.013,.0023);
    float h=saturate(v.x/.329);
    float lip=-(.068+.018*spray)*pow(max(0.,h),.672)*(1.-h);
    float fold=bell(v.y-lip+.0023*spray,.0025)+.431*bell(v.y-.477*lip,.0055);
    float leaf=G(.002,.057,h)*G(.922,.426,h);
    float mist=fb(v*float2(15.6,81.41)+float2(phase*8.7,phase*20.));
    float veil=bell(v.y-.681*lip,.022)*G(.314,.849,mist)*leaf;
    c+=daylight*(.54*fold*leaf+.226*veil)*travel;
    c+=daylight*((V*.639+ripple*.093+seam*.457)*crest+sheet*(.138+.392*dash)*bell(y,.009));
    c+=daylight*travel*(.177*bell(v.x,.213)*bell(v.y,.035)+.271*bell(length(v),.015));
    return c;
}
float3 reflection(float3 c,float2 uv,float grain){
    if(phase<.079 || phase>.666 || uv.y<surface-.021)return c;
    float depth=uv.y-surface;
    float s1=n(float2(uv.x*7.613+phase*4.5,uv.y*331.132+phase*1.7));
    float s2=n(float2(uv.x*15.74,uv.y*497.319+seconds*.48));
    float2 mirror=norm(uv);
    mirror.x+=(s1-.49)*(.031+depth*.137);
    mirror.y=surface-.5-1.78*depth+.019*(s2-.51)+.033*(s1-.45);
    Line a=aim();
    float2 b=weapon(a,mirror);
    if(b.x<-.054 || b.x>1.27)return c;
    float shine=G(.973,.051,b.x)*G(-.036,.012,b.x);
    float defocus=.0044+.036*depth;
    float glint=bell(b.y,defocus+.018)*G(.081,.404,phase)*G(.891,.061,depth);
    float silk=glint*shine*(.357+.623*G(.261,.698,s1));
    c+=daylight*silk*(.282+.088*grain)*G(-.002,.018,depth);
    return c;
}
float4 moonlit(float2 uv,float2 q,float noise,float grain){
    float age=phase-contact;
    float shade=noise-.5;
    float2 v=float2((uv.x-skimX)*aspect,uv.y-surface);
    float x=length(v/float2(max(.734,aspect*.914),1.));
    float cloud=fb(q*float2(4.81,7.91)+17.67+float2(-.227,.063)*seconds);
    float rollOut=G(-.183,.059,x-.147-shade*.513+G(.018,.371,age)*(-1.634));
    float opened=G(.027,.176,age)*(.017+.983*(1.-rollOut));
    float3 rgb=0;
    [branch] if(opened<.999)rgb=nearLake(uv,grain,cloud);
    [branch] if(opened>.0001){
        float3 mountains=view(uv);
        mountains=rippledLake(mountains,uv,grain,noise);
        float humid=G(.25,.819,cloud)*bell(uv.y-.544,.156)*G(.971,.274,Y(mountains));
        mountains=lerp(mountains,daylight,.263*humid);
        rgb=lerp(rgb,mountains,opened);
    }
    if(phase<.678){
        float3 nearScene=rgb;
        rgb=reflection(rgb,uv,grain);
        rgb=spring(rgb,q,uv,grain,cloud);
        rgb=bambooDepth(rgb,nearScene,uv,q,grain);
    }
    float frontRain=rainfall(q+float2(.33,.62),seconds*1.44,15.);
    rgb+=daylight*.148*frontRain*(1.-opened);
    rgb=jet(rgb,uv,phase-.052,grain,drawX);
    if(phase>.101 && phase<.371){
        float2 offset=float2((uv.x-drawX)*aspect,(uv.y-surface)*6.);
        float t=phase-.099;
        float d=length(offset);
        float p=fb(float2(147.*uv.x,53.*uv.y-.883*seconds));
        float spray=bell(d-.011-.648*t+.012*(p-.5),.009);
        float wet=bell(d-.074-.689*t,.0053);
        float base=bell(offset.x,.076)*bell(offset.y,.056);
        rgb+=daylight*G(.102,.159,phase)*G(.368,.241,phase)*
            ((.213*spray+.079*wet)*(.31+p)+base*(.111+.184*p));
    }
    rgb=skating(rgb,uv,grain);
    rgb+=(grain-.5)*.017;
    // The reveal and its return are contiguous painted apertures.
    float enter=G(-.183,.182,phase*14.1-.045-.62*(1.-uv.x)-.29*(1.-uv.y)+.31*shade);
    float tail=G(-.261,.14,1.228+.287*shade-.33*x-1.664*G(.0,1.,fade));
    return float4(saturate(rgb),enter*tail);
}
// Articulated ink dragon. The lens, the orbit and the sword occupy
// different spaces. All material coordinates are in the original drawing.
static const float DA=1672./941.;
static const float lensD=2.42;
static const float2 orbit=float2(995./1672.,398./941.);
float4 bone(int i){return spine.Load(int3(i,2,0));}
float2 headSpace(float2 q){
    float4 o=bone(2);
    return rotate((q-o.xy)/o.z,-o.w);
}
float2 faceUV(float2 v){return orbit+v/float2(DA,1);}
float2 faceMetric(float2 uv){return (uv-orbit)*float2(DA,1);}
struct Cranium{float2 uv;float4 mass;float3 raw;float2 p;float edge;float2 axis;float2 wander;};
Cranium cranium(float2 q){
    float2 p=headSpace(q);
    float4 a=bone(3);
    float3x3 inverseR=float3x3(
        a.x,a.y*a.w,-a.y*a.z,
        0.,a.z,a.w,
        a.y,-a.x*a.w,a.x*a.z);
    float3 origin=mul(inverseR,float3(p,0.));
    float3 direction=mul(inverseR,float3(p/lensD,1.));
    float3 slope=direction/max(.29,direction.z);
    float2 xy=origin.xy-slope.xy*origin.z;
    float2 tex=faceUV(xy);
    [unroll]for(int step=0;step<3;step++){
        float depth=(anatomy.SampleLevel(clampSampler,tex,0).r-.5)/1.84;
        tex=faceUV((xy+depth*slope.xy)/(1.+depth/lensD));
    }
    Cranium f;
    f.uv=tex;f.axis=xy;f.wander=slope.xy;
    f.mass=anatomy.SampleLevel(clampSampler,tex,0);
    f.raw=storm.SampleLevel(clampSampler,tex,0).rgb;
    f.p=faceMetric(tex);
    f.edge=(f.mass.g-.5)*.168;
    return f;
}
// The upper lid drops toward the curved lower rim, while the pupil tracks
// the point on a globe. There is only one moving specular reflection.
float3 pupilOfStorm(float3 pigment,float2 uv,float grain){
    float2 d=uv*float2(1672.,941.);
    float2 e=d-float2(995.,398.);
    if(abs(e.x)>78. || abs(e.y)>59.)return pigment;
    float4 lids=bone(4);
    float u=(d.x-960.)/92.;
    float s=saturate(u);
    float sky=417.45-57.24*u+.37*sin(10.52*u);
    float rim=418.37+4.4*s-61.3*s*s*s*s+.34*cos(s*15.);
    float height=max(.01,rim-sky);
    float opened=saturate(lids.y);
    float top=rim-height*opened+1.38*(grain-.52);
    float aa=clamp(.672*941./(size.y*bone(2).z),.421,2.);
    float red=G(.037,.144,pigment.r-pigment.g);
    float domain=G(-.044,.029,u)*G(1.051,.978,u);
    float membrane=G(sky-2.-aa,sky+1.,d.y)*G(rim+2.25+aa,rim,d.y)*domain;
    float cut=G(top-aa,top+aa,d.y)*G(rim+aa,rim-aa,d.y)*domain*G(.0,.129,opened);
    float3 base=lerp(pigment,lampBlack*.9,saturate(max(red,membrane)));
    float sheet=fb(e*float2(.067,.251)+float2(.036*d.y,.022*d.x));
    float ridge=exp2(-abs(d.y-top)*.743)*domain;
    float edge=bell(d.y-rim-3.,.94)*domain*G(.34,.69,sheet);
    base+=float3(.126,.091,.074)*edge;
    float gleam=lids.w;
    float2 v=float2(e.x-(lids.z-.38)*29.,d.y-402.+.48*(e.x-3.));
    float pupil=(v.x-.161*v.y)/(4.84-1.38*gleam);
    float slit=abs(pupil)-G(16.6,6.1,abs(v.y))*.82;
    float hue=G(-15.,11.,v.y)*.284+sheet*.401+.239*G(.062,.421,u)+.18*gleam;
    float stria=fb(float2(v.x*.41,v.y*.034));
    float3 iris=lerp(float3(.35,.027,.012),float3(.952,.239,.084),saturate(hue-.048+.265*stria));
    iris*=.62+.38*G(.0,4.6,d.y-top);
    iris+=float3(.259,.113,.022)*gleam*bell(v.x+1.2,12.);
    iris=lerp(iris,lampBlack,G(.112+aa*.12,-.174,slit)*G(17.,13.,v.y));
    float shine=bell(length(v-float2(4.52,1.17)),1.57);
    float flare=bell(v.x+6.9,16.83)*bell(v.y-8.66,1.662);
    iris+=gold*(shine*(.64+1.136*gleam)+flare*.34*gleam);
    float3 outc=lerp(base,iris,cut);
    outc+=float3(.441,.072,.017)*ridge*opened*(.24+.58*gleam);
    return outc+float3(.094,.012,.003)*bell(length(e),34.)*opened*gleam;
}
// Sample a projected arc in its own local coordinate system. The lookup
// finds the material point along the strand, so the dry-brush grain sticks
// to a moving feeler when it whips around the edge of the sword.
float4 filament(float2 p,int w,float grain){
    float4 bound=bone(6+w);
    float x=p.x*bound.z;
    if(x<bound.x || x>bound.y)return 0.;
    float col=(x-bound.x)/max(.0001,bound.y-bound.x);
    float4 a=spine.SampleLevel(clampSampler,float2((.5+128.*col)/129.,(w+3.5)/11.),0);
    float t=a.x;
    float v=p.y-a.y;
    float aa=.648/(size.y*bone(2).z);
    if(abs(v)>.024+aa)return 0.;
    float y=v/(.00071+a.w);
    float hairs=n(float2(91.32*t+27*w,y*9.4+1.3));
    float wet=n(float2(41.6*t,y*1.733+13*w));
    float width=a.w*(.614+.356*wet+.133*grain+.156*hairs);
    float core=G(width+aa,max(-aa,width-aa),abs(v));
    float leaf=G(.0,.018,t)*G(1.,.88,t);
    float ink=G(.144,.753,hairs+.161*grain+.484*G(.75,.34,abs(y)));
    float trace=G(.00061+aa,.0,abs(v+a.w*1.704))*G(.416,.811,wet);
    float3 c=lerp(float3(.477,.407,.371),paper,.449+.37*wet+.246*ink);
    c*=1.-.18*G(.0,.11,a.z);
    float opacity=leaf*saturate(core*(.393+.721*ink)+.443*trace);
    return float4(saturate(c)*opacity,opacity);
}
float4 tendrils(float2 q,float grain){
    float2 p=headSpace(q);
    if(p.y<-.334||p.y>.865||p.x>.375)return 0.;
    float4 near=filament(p,0,grain);
    float4 rear=filament(p,1,grain);
    float4 farW=filament(p,2,grain);
    float4 farB=filament(p,3,grain);
    return near+(1.-near.a)*(rear+(1.-rear.a)*(farW+.877*farB*(1.-farW.a)));
}
// The first shot is nothing but the pass in a storm. An approaching
// cloud crosses the far sun, then darkness releases the eye underneath.
float3 airAbovePass(float2 uv,float2 q,float ink,float grain,float u){
    float2 p=lair(uv);
    float wind=G(0.,.446,u)+.25*G(.355,.818,u);
    float2 a=uv*float2(.846,.919)+float2(.019,.071)+float2(.096,-.046)*wind;
    float3 cloud=gap.SampleLevel(clampSampler,a,0).rgb;
    float2 b=float2(.968,.928)-uv*float2(.796,.782)+float2(-.157,.044)*wind;
    float3 low=gap.SampleLevel(clampSampler,b,0).rgb;
    float w=fb(q*float2(2.74,5.662)+float2(.283,-.213)*wind);
    float funnel=fb(q*float2(3.74,11.36)+float2(1.036,-.753)*wind);
    float2 lut=float2(.012,.014)+float2(.311,.368)*(.5+.393*sin(float2(p.x*8.43+.34*wind,p.y*5.616-.331*wind)+.222*(w-.52)));
    float3 dust=storm.SampleLevel(clampSampler,lut,0).rgb;
    float belly=G(.671,.855,uv.y+.38*(w-.5)-.117*uv.x);
    float rim=G(.22,.91,q.y+.642*ink+1.27*funnel-.89);
    float3 c=lerp(cloud,low,.157+.43*rim);
    c=lerp(c,dust,.266-.179*belly);
    c=lerp(c,lampBlack,.352*belly*(1.11-.61*ink)+.169*rim);
    // Slide across the near cloud at a different depth. Coordinates remain
    // in nearly square texels, especially in the high-frequency ink fringe.
    float2 field=(p-float2(.46,.834))*float2(.941,.965)+float2(.50,.82);
    field+=float2(.037,-.007)*G(.19,.778,u);
    float2 lowerTC=field+float2(.014*(w-.45),.016*(ink-.43));
    float3 darkCloud=storm.SampleLevel(clampSampler,lowerTC,0).rgb;
    float ridge=.792-.168*G(.421,.984,lowerTC.x);
    float edgeCloud=G(.411,.563,lowerTC.x);
    float layerY=G(ridge-.092,ridge+.043,lowerTC.y+.079*(ink-.529));
    float2 lowTC=float2(1.031-.856*uv.x-.128*G(.213,.694,u),1.014-.873*uv.y);
    float3 fresh=gap.SampleLevel(clampSampler,lowTC,0).rgb;
    c=lerp(c,low*.88,G(.48,.954,uv.y+.067*(w-.489))*.47);
    c=lerp(c,darkCloud,.872*layerY*G(.112,.372,u)*G(1.,.974,lowerTC.x)*(.126+.874*edgeCloud));
    c=lerp(c,fresh, .491*G(.755,.961,uv.y+.115*(funnel-.48))*G(.756,.315,Y(fresh)));
    float fibre=G(.465,.732,funnel+.197*(ink-.5));
    c*=.963+.058*grain+.062*(fibre-.44);

    float breath=G(.19,.41,u);
    c*=.613+.371*breath+.149*(w-.493);
    float shutter=G(.024,.156,u);
    if(u<.232){
        float turn=G(.0,.19,u);
        float2 ar=float2(1.,1.02);
        float2 passUV=plate.xy+(float2(.566,.487)+(uv-.5)*ar*(.901-.273*turn)+float2(-.104,.153)*turn)*plate.zw;
        float3 peak=scenery.SampleLevel(clampSampler,passUV,0).rgb;
        float sun=G(.099,.459,peak.r-peak.g);
        float value=Y(peak);
        float3 land=lerp(lampBlack,paper,(.117+.895*value)*(.696+.108*ink));
        land=lerp(land,float3(.637,.209,.105)*(.8+.153*grain+.27*w),sun);
        float first=fb(q*float2(3.45,6.88)+float2(2.49,-.814)*turn);
        float ground=G(.341,.843,first+.181*ink-.012+uv.y*.13);
        float horizon=32.*p.x-21.3*uv.y;
        float smoke=fb(float2(6.17*p.x+2.5*turn+1.6*first,horizon*.542));
        float lane=uv.x+.891*(.6-uv.y)+.658*(first-.5)+.236*(ink-.47);
        float giant=G(1.36-.025*ink,.514,lane+1.846*shutter-.426);
        float near=G(.346,.733,.506*smoke+.494*first+.049);
        float3 back=lerp(land,low,(.18+.272*ground)*(1.-.41*sun));
        float3 cloudbank=lerp(lampBlack,dust,.11+.254*first+.23*near);
        float rush=G(.033,.153,u);
        land=lerp(back,cloudbank,ground*(.32+.451*G(.574,.92,uv.y)));
        float3 darkness=lerp(lampBlack,cloudbank,.449*near);
        float sweep=G(.71,-.36,uv.x-.301+.38*(smoke-.5)+.45*(first-.5)+1.662*rush-.973);
        float opening=G(.108,.221,u);
        float3 veil=lerp(darkness,land,min(giant,.794+.206*sweep));
        c=lerp(veil,c,opening);
    }
    return c;
}
// The throat attaches to the fixed maxilla. The mandible turns around
// the hinge under the ear. Edges are evaluated on the rotating bone, so
// the lower lip and the teeth never detach from the tip of the jaw.
float roofLine(float x){
    float t=saturate((x-.282)/.281);
    return .731-.122*t-.018*G(.023,.287,t)+.009*G(.316,.62,t)+.0035*sin(t*12.);
}
float2 jawBasis(Cranium f){
    // Keep teeth on the maxillary ridge, independent of cheek depth.
    float2 p=f.uv;
    if(p.y>.504 && p.x<.659){
        [unroll]for(int i=0;i<2;i++){
            float2 socket=float2(p.x,roofLine(p.x)-.005);
            float z=(anatomy.SampleLevel(clampSampler,socket,0).r-.5)/1.84;
            p=faceUV((f.axis+z*f.wander)/(1.+z/lensD));
        }
    }
    return p;
}
float4 ivory(float2 p,float grain,float rough,float angle){
    float along=(p.y-.679)/.079;
    float tilt=saturate(along);
    float centre=.3614+.01017*tilt*tilt-.0026*sin(tilt*3.142);
    float radius=.0093*max(.071,pow(saturate(1.-tilt),.836))+.00043;
    float across=(p.x-centre)/radius;
    float edge=G(1.078,.924,abs(across))*G(-.04,.196,along)*G(1.014,.94,along);
    float2 toothUV=float2(.3642+.51*radius*across,.696+.052*tilt);
    float3 colour=storm.SampleLevel(clampSampler,toothUV,0).rgb;
    float glaze=bell(across+.163,.419)*G(.084,.578,along);
    float bevel=G(-1.,-.754,across)*G(1.,.354,across);
    float root=G(.067,.441,along);
    float3 warm=lerp(lampBlack,lerp(float3(.498,.413,.334),paper,.387*glaze+.18*grain),bevel*root);
    float3 enamel=lerp(colour*.835,warm,.216+.272*G(.034,.194,angle));
    enamel+=paper*.121*glaze*(.292+.631*rough);
    enamel*=.74+.156*grain+.18*rough;
    return float4(enamel*edge,edge);
}
float3 beardMouth(float3 c,float2 p,float grain,float rough){
    float angle=bone(4).x;
    if(angle<.001 || p.x<.219 || p.x>.621 || p.y<.55 || p.y>.996)return c;
    float2 hinge=float2(.553,.603);
    float2 joint=hinge+rotate((p-hinge)*float2(DA,1.),angle)/float2(DA,1.);
    float t=(joint.x-.27)/.291;
    float root=G(.277,.302,p.x)*G(.578,.508,p.x);
    float open=G(.001,.068,angle);
    float d=p.y-roofLine(p.x);
    float bottom=joint.y-roofLine(joint.x);
    float2 q=float2(t,bottom);
    float bristle=fb(q*float2(19.31,149.4)+17.72);
    float fringe=fb(q*float2(11.21,36.23)+21.9);
    float fleck=(bristle-.483)*.009+(rough-.49)*.019;
    float openingT=saturate(d/max(.013,d-bottom));
    float openingEdge=.281+.059*pow(saturate(sin(3.14159*openingT)),.58)+fleck*.727;
    openingEdge+=.013*G(.63,.12,openingT);
    float throat=G(-.019,-.003,d+.47*fleck)*G(.019,.009,bottom+fleck)*G(openingEdge-.005,openingEdge+.009,p.x);
    float tongue=G(-.042,.014,bottom)*G(.018,.054,d);
    float tongueEdge=bottom+.018+.022*bell(t-.371,.146)+.003*(fringe-.5);
    float breath=G(.397,.623,rough+.151*bristle)*G(.047,.122,angle);
    float3 interior=lampBlack*.618+float3(.136,.028,.009)*tongue*G(.218,.879,rough);
    interior+=float3(.294,.044,.012)*(G(-.008,.011,tongueEdge)*.446+.588*bell(tongueEdge,.011))*G(.573,.204,t)*(.206+.528*breath);
    interior+=float3(.112,.059,.02)*bell(d-.006,.011)*(.169+.71*bristle);
    interior+=float3(.232,.026,.008)*bell(bottom+.015,.009)*tongue*(.372+bristle);
    c=lerp(c,interior,throat*root*open);
    float2 chin=float2(.012+.529*t,.805-.102*t-1.686*bottom);
    float4 tex=crown.SampleLevel(clampSampler,chin,0);
    float3 leather=tex.rgb/max(.014,tex.a);
    // Only the ebony and dry bristle regions of the engraving. Reserve
    // the brightest iron-white marks for actual teeth.
    float boneTone=G(.007,-.004,bottom);
    float pigment=Y(leather);
    leather=lerp(leather,leather*(.336+.366*fringe),
         (1.-boneTone)*G(.326,.66,pigment));
    float tendon=G(.397,.855,Y(leather));
    float hairs=fb(q*float2(12.29,116.8)+8.6);
    float tuft=.041+.046*bell(t-.131,.123)+.018*bell(t-.517,.249)+.071*(fringe-.55);
    float rounding=max(.0,bottom)*max(.0,.236-t);
    float edge=G(.0,.019,t-6.45*rounding+fleck*1.15)*G(.979,.661,t);
    float tail=G(.021,-.014,bottom-tuft+.043*(hairs-.5)+fleck);
    float grainy=G(.011,-.002,bottom-tuft-.074*(bristle-.4));
    float rim=G(-.016,-.001,bottom+fleck);
    float gum=G(-.009,.003,bottom+fleck*.433);
    float base=G(-.058,-.027,bottom+fleck)*G(.222,.981,tex.a)*max(gum,G(.635,.911,Y(leather)));
    float stroke=lerp(tail,max(tail,.593*grainy),.77);
    float chinStart=G(-.007,.037,t-.23*bottom+fleck);
    float lowerEdge=G(.054,.01,bottom-.02+fleck);
    float jaw=saturate(base+rim)*max(edge*stroke,chinStart*G(.264,.048,t)*lowerEdge);
    float3 tone=lerp(lampBlack,leather,.558+.322*tendon+.101*fringe);
    tone+=paper*G(.621,.896,hairs+.28*grain)*G(.226,.071,t)*.24;
    float whisk=G(.74,.516,t)*G(.044,.102,bottom)*G(.403,.715,bristle);
    tone=lerp(tone,lampBlack,.451*whisk);
    tone+=float3(.262,.193,.117)*bell(bottom-.004,.0022)*(.237+.851*bristle);
    tone+=float3(.154,.049,.024)*G(.821,.214,t)*bell(bottom,.019)*grain;
    tone=lerp(tone,lampBlack,.677*G(.019,.055,bottom)*G(.469,.145,bristle));
    float down=G(.611,.947,bristle+.34*(grain-.512))*G(.026,.071,bottom);
    tone+=paper*down*.173;
    float lit=G(.743,.937,Y(leather)+.22*grain)*G(.022,-.003,bottom);
    tone+=paper*lit*.067;
    float filaments=fb(float2(8.749*t,137.*bottom+4.82*sin(6.*t+.4)));
    float beard=G(-.005,.191,t)*G(.758,.282,t)*G(.191,.039,bottom+.058*(bristle-.423))*G(.029,.074,bottom);
    float fly=G(.348,.763,filaments)*beard;
    c=lerp(c,lerp(lampBlack,tone,.394),.881*open*fly);
    return lerp(c,tone,open*jaw);
}
// Each mane brush has a distinct root, bend wave, taper, and wind lag.
// The attachment is below the skull surface. Its tips rake through the
// cloud instead of ending on the edge of the original drawing.
float3 flyaway(float3 c,float2 p,int w,float grain,float ink,float opacity){
    float4 bound=bone(6+w);
    if(p.x<bound.x || p.x>bound.y)return c;
    float col=(p.x-bound.x)/(bound.y-bound.x);
    float4 a=spine.SampleLevel(clampSampler,float2((.5+128.*col)/129.,(w+3.5)/11.),0);
    float t=a.x;
    float z=(p.y-a.y)/(w==5?.119:w==7?.226:.181);
    if(abs(z)>1.42)return c;
    float raw=fb(float2(9.3*t+w*4.353,z*3.193));
    float width=.95*(.616+.54*raw)*G(1.056,.18,t);
    float taper=G(.0,.171,t)*G(.987,.661,t);
    float slope=(z+.357*(raw-.493)+.03*(ink-.44));
    float threads=fb(float2(t*12.3+51.*w,slope*73.65));
    float curl=slope+.208*(threads-.473);
    float coverage=G(width+.246,.023,abs(curl))*taper*opacity;
    coverage*=1.-.794*G(.252,.585,t)*G(1.94,3.44,aspect);
    float sheen=G(.43,.878,.653*threads+.257*raw+.09*grain);
    float high=bell(slope+.491,.071)*G(.288,.72,threads+.14*grain);
    float3 colour=lerp(lampBlack,float3(.297,.256,.228),sheen);
    colour=lerp(colour,paper,.627*high);
    return lerp(c,colour,coverage*.917*G(.19,.669,.548*raw+.43*threads+.16*grain));
}
float3 mane(float3 c,float2 q,float grain,float rough,float amount){
    float2 p=headSpace(q);
    if(p.x<-.061 || p.y>.601 || amount<.005)return c;
    [unroll]for(int w=4;w<8;w++)c=flyaway(c,p,w,grain,rough,amount);
    return c;
}
// Main photographic pass. An independent veil of cloud conceals the
// approaching animal. Eye, cheek, underjaw and windblown hair are exposed
// in that order. 'mask' goes to the sword pass for correct depth sorting.
float3 manifestation(float2 uv,float2 q,float ink,float grain,out float mask,out float4 hair){
    float u=contact;
    float3 sky=airAbovePass(uv,q,ink,grain,u);
    mask=0.;hair=0.;
    if(u<.112)return sky;
    float4 state=bone(5);
    float4 origin=bone(2);
    Cranium f=cranium(q);
    float2 a=f.uv;
    float3 pigment=f.raw;
    float2 h=f.p;
    float lengthEye=length(h);
    float weight=G(.125,.255,u);
    float reveal=G(.118,.349,u);
    float billow=fb(float2(4.21*q.x+1.938*reveal,8.751*q.y-.447*reveal)+18.03);
    float wind=fb(float2(4.733*q.x-1.835*reveal,6.887*q.y+1.179*reveal)+13.41);
    float proximity=length(h*float2(.901,1.053));
    float cloud=proximity+.268*(wind-.53)+.177*(billow-.5)+.083*(ink-.5);
    float first=G(.061,.355,u);
    float eyeLift=bell(proximity,.176)*G(.12,.203,u);
    float sight=G(-.274,.079,-.522+1.54*reveal-cloud+.318*eyeLift);
    float wake=G(.335,.414,u);
    float clear=saturate(sight+.213*eyeLift+.49*wake);
    float atRim=G(.007,.113,a.y+.086*(wind-.471))*G(.038,.184,1.-a.x+.059*(ink-.486));
    float upper=G(-.033,.214,a.y+.057*(billow-.57))*G(1.043,.857,a.x+.032*(ink-.5));
    float edge=G(-.069,.013,f.edge);
    float mass=G(-.007,.022,f.edge);
    // Lift the near barbel off the snout; material at either side supplies
    // the underlying dark scale. Its entire stroke is re-drawn in 3-D.
    if(f.mass.a>.001){
        float2 d=float2(0.,.0179);
        float3 side0=storm.SampleLevel(clampSampler,a-d,0).rgb;
        float3 side1=storm.SampleLevel(clampSampler,a+d,0).rgb;
        float3 skin=min(side0,side1)*1.049;
        pigment=lerp(pigment,min(skin,pigment),G(.009,.181,f.mass.a)*G(.021,.149,Y(pigment)-Y(skin)));
    }
    float value=Y(pigment);
    float detail=G(.731,.25,value);
    float cover=G(.24,.345,a.x)*G(.706,.58,a.y);
    float flesh=G(.24,.25,a.x)*G(.451,.704,a.y)*G(.777,.74,a.y);
    float nape=G(.526,.762,a.x);
    float body=G(.219,.273,a.x);
    float haze=G(-.085,.029,f.edge+.023*(ink-.441));
    float rim=G(.394,.483,a.x)*G(.53,.22,a.y);
    float solid=G(.056,.102,f.edge)*G(.621,.434,value);
    float opacity=saturate((mass*.317+.683*edge)*(detail+.325*G(.031,.068,f.edge))+.116*haze*detail);
    opacity=max(opacity,.93*solid);
    float unpainted=G(.483,.367,a.x)*G(.554,.366,a.y)*G(.33,.537,value);
    opacity*=1.-unpainted;
    opacity=lerp(opacity,max(opacity,G(.461,.219,value)*G(-.071,.01,f.edge)),rim);
    opacity*=G(.23,.241,a.x)*G(1.,.945,a.x+.04*(wind-.5))*G(.886,.776,a.y)*G(-.001,.036,a.y+.042*(billow-.5));
    float chin=G(.315,.354,a.x)*G(.509,.391,a.x);
    float lift=bone(4).x;
    float jawFold=G(.037,.139,lift);
    float cheek=G(.582,.335,a.x)*G(.287,.341,a.x);
    opacity*=1.-G(.0,.034,lift)*cheek*G(-.018,.006,a.y-roofLine(a.x)+.012*(ink-.447));
    float4 boneColor=bone(4);
    pigment=pupilOfStorm(pigment,a,grain);
    float nearEye=bell(lengthEye,.191);
    float hot=G(.091,.236,pigment.r-pigment.g);
    float gleam=boneColor.w;
    float darken=G(.052,.422,proximity)*(1.-G(.18,.359,u));
    float front=G(.003,.087,f.edge);
    float close=G(.359,.195,u);
    float stripe=fb(h*float2(21.6,65.2)+.272*ink);
    float sheen=G(.279,.468,value)*G(.281,.789,stripe+.233*grain);
    float crest=G(.14,.736,Y(pigment)+.14*grain);
    float falloff=G(.531,.392,a.y)*G(.278,.487,a.x);
    pigment*=.51+.49*G(.166,.339,u);
    pigment*=1.-.663*darken;
    pigment+=paper*sheen*(.113*state.x+.177*boneColor.w*nearEye+.138*close);
    pigment+=float3(.062,.015,.008)*nearEye*gleam;
    pigment+=float3(.604,.085,.024)*hot*nearEye*(.39*close+.179*gleam);
    pigment+=float3(.13,.045,.018)*G(.141,.187,u)*G(.31,.211,u)*bell(length(h+float2(.028,.011)),.112);
    float seep=G(.0,.295,u)*G(.317,.196,u);
    float3 firstSky=lerp(sky,lampBlack,seep*.709);
    float3 wakeBrush=mane(firstSky,q,grain,ink,G(.246,.37,u));
    float2 jawUV=jawBasis(f);
    float3 base=beardMouth(wakeBrush,jawUV,grain,ink);
    float4 tooth=0;
    if(jawUV.x>.334 && jawUV.x<.414 && jawUV.y>.653 && jawUV.y<.776)
        tooth=ivory(jawUV,grain,ink,lift);
    float fang=tooth.a;
    base=lerp(base,pigment,opacity);
    base=over(base,tooth);
    float3 picture=lerp(firstSky,base,clear);
    float veil=G(.426,.817,wind+.372*(billow-.529)+.264*(ink-.451));
    picture=lerp(picture,lerp(lampBlack,sky,.351+.51*ink),veil*(1.-clear)*.488);
    // Expelled vapour under the nostril, spreading out across the lens.
    float2 breath=rotate(h-float2(-.517,.219),.36);
    float rush=G(.37,.482,u);
    float puff=G(.36,.434,u)*G(.584,.473,u);
    float2 air=breath+float2(.429*rush,-.052*rush);
    float jet=fb(air*float2(8.321,27.56)+.327*ink);
    float steam=bell(air.x,.239)*bell(air.y,.055+.091*rush)*G(.041,-.127,breath.x);
    picture=lerp(picture,paper,steam*puff*.583*G(.365,.842,jet+.296*(billow-.467)));
    float jaw=G(.003,.034,f.edge)*G(.211,.268,a.x)*G(.503,.395,a.x)*G(.547,.618,a.y);
    float overlap=G(.356,.488,u)*G(.847,.798,u);
    mask=clear*overlap*max(jaw,fang);
    hair=tendrils(q,grain)*G(.231,.387,u)*clear;
    return picture;
}

float3 clearing(float2 uv,float2 q,float rough,float shade){
    float3 c=view(uv);
    float breeze=fb(q*float2(3.17,14.87)+float2(-seconds*.854,.119*seconds)+4.5);
    float high=G(.215,.783,breeze)*bell(uv.y-.548,.203);
    float crest=G(.465,.02,abs(uv.x-.635))*G(.526,.028,abs(uv.y-.44));
    float cinder=G(.06,.286,c.r-c.g);
    float3 pale=paper*(.875+.133*breeze);
    c=lerp(c,pale,high*(.197-.151*cinder)*G(.181,.408,Y(c)));
    c+=float3(.13,.069,.028)*crest*cinder*G(.501,.762,phase);
    return c;
}

// Perspective relief for the forepaw. The wrist emerges from the same
// bank as the mane. Thumb and palm pass behind the guard, nails over it.
float pawMass(float2 p){
    float2 palm=(p-float2(.389,.631))/float2(.158,.201);
    float2 tendon=rotate((p-float2(.68,.396))*float2(1.,.667),.719)/float2(.241,.096);
    return .073*sqrt(saturate(1.-dot(palm,palm)))+.044*sqrt(saturate(1.-dot(tendon,tendon)));
}
float4 fiveClaws(float2 q,float2 b,float grain,float ink,out float front){
    front=0.;
    float4 palm=spine.Load(int3(0,2,0));
    float4 joint=spine.Load(int3(1,2,0));
    if(joint.z<.002)return 0.;
    float2 at=rotate((q+float2(.5*aspect,.5)-palm.xy)/palm.z,-palm.w);
    if(any(abs(at)>float2(.824,.557)))return 0.;
    float3 X=float3(cos(joint.x),0.,sin(joint.x));
    float3 Y0=float3(0.,1.,0.);
    float3 B=Y0*cos(joint.y)+cross(X,Y0)*sin(joint.y);
    float3 Z=cross(X,B);
    float3 ray=float3(X.z,B.z,Z.z);
    float3 origin=float3(dot(at,X.xy),dot(at,B.xy),dot(at,Z.xy));
    float3 v=origin-ray*origin.z/ray.z;
    float2 center=float2(.385,.618);
    [unroll]for(int i=0;i<2;i++){
        float z=pawMass(center+v.xy*float2(1.,1.5));
        v=origin+ray*((z-origin.z)/ray.z);
    }
    float2 tex=center+v.xy*float2(1.,1.5);
    if(any(tex<=0.) || any(tex>=1.))return 0.;
    float2 aa=float2(.238,.361)/(palm.z*size.y);
    float4 sample0=(claw.SampleLevel(clampSampler,tex-aa,0)+claw.SampleLevel(clampSampler,tex+aa,0))*.5;
    float3 color=sample0.rgb/max(.002,sample0.a);
    float plume=fb(tex*float2(5.,11.94)+float2(-1.18,1.74)*seconds);
    float roll=G(.126,.354,tex.y+.349*(.597-tex.x)+.219*(plume-.479));
    float nape=G(.873,.46,tex.x-.453*(tex.y-.382)+.29*(ink-.5))*roll;
    float l=Y(color);
    float shine=G(.38,.91,l);
    float wet=fb(tex*float2(12.219,23.78)+23.);
    float lit=G(-.053,.157,.56*(joint.z-1.)+.258*wet+.152*(ink-.561)+.07*shine);
    float clear=G(.316,.831,sample0.a);
    float reveal=G(.003,.766,joint.z);
    float fog=G(.367,.661,plume+.183*(wet-.53));
    float opacity=lit*clear*reveal*nape*(.907-.386*fog+.164*shine);
    float contact=bell(b.y-.014,.036);
    color=lerp(lampBlack,color,.343+.458*shine);
    color+=paper*(wet-.49)*.14+float3(1.,.332,.112)*contact*(.031+.282*shine);
    float wrist=G(.643,.557,tex.y+.105*(.37-tex.x));
    front=1.-wrist;
    return float4(saturate(color)*opacity,opacity);
}

// The projected curve is monotone in blade X. Its width is brush pressure,
// not the radius of an animal. Wet and broken marks meet only on one edge.
// Keep the back and front passes separate where the ink rolls into the fuller.
float4 curlOfInk(float2 b,float span,float rough,float grain,out float front){
    front=0.;
    float t=(b.x-.027)/1.066;
    if(t<0. || t>1. || abs(b.y)>.398 || phase<.242 || phase>.728)return 0.;
    float u=(t*128.+.5)/129.;
    float4 pos=spine.SampleLevel(clampSampler,float2(u,.5/11.),0);
    float4 state=spine.SampleLevel(clampSampler,float2(u,1.5/11.),0);
    float pressure=state.z*(1.-state.y);
    if(pressure<.005)return 0.;
    float x=state.x;
    float h=pos.w;
    float raw=(b.y-pos.y)/max(h,.001);
    if(abs(raw)>3.9)return 0.;
    float wind=G(.289,.696,phase);
    float2 advect=float2(x+.695*wind,raw);
    float cloudy=fb(advect*float2(7.6,.782)+44.);
    float dry=fb(advect*float2(8.3,13.8)+4.);
    float outlier=n(advect*float2(11.536,54.37));
    float flow=raw+.688*(cloudy-.491)+.147*(dry-.523);
    float feather=.505*cloudy+.276*dry+.165*outlier+.054*grain;
    float taper=G(.041,.157,t)*G(.977,.848,t);
    float drag=bell(flow+.503,.62)*G(.144,.824,feather);
    float fill=G(-1.046,-.062,flow)*G(.278,-.419,flow+.442*(dry-.47));
    float mist=bell(flow-.626,1.29)*G(.389,.828,feather+.152*(rough-.5));
    float contour=flow-.124-.13*sin(11.68*x+wind*2.3);
    float aa=.612/(h*span*size.y);
    float gleam=G(.031+aa,.001,abs(contour))*(.319+.623*dry);
    float scratch=G(.015+aa,.0,abs(flow+.528+.253*sin(x*12.7)))*G(.373,.691,feather);
    float end=G(.049,.318,t)*G(.97,.67,t);
    float value=G(.57,.898,feather+.156*grain);
    float3 tone=lerp(lampBlack,float3(.534,.486,.423),.093+.581*value);
    tone=lerp(tone,paper,saturate(gleam+.58*scratch));
    tone+=float3(.573,.206,.055)*bell(b.y,.031)*G(.387,.554,phase)*(.334+.561*gleam);
    float cover=pressure*taper*saturate(1.07*fill+.61*drag+.578*mist+.863*gleam+.402*scratch)*(.823+.177*end);
    front=G(-.012,.013,pos.z);
    return float4(saturate(tone)*cover,cover);
}
float3 incarnation(float3 c,float2 uv,float2 q,float grain,float ink,float presence,float muzzleCover){
    Line a=aim();
    float2 b=weapon(a,q);
    if(b.x<-.501 || b.x>1.72 || abs(b.y)>.587)return c;
    float4 steel=sword(q,grain,true);
    float4 silk=0,foot=0;
    float front=0.,high=0.;
    float4 pose=spine.Load(int3(1,2,0));
    if(phase>.248 && phase<.616)foot=fiveClaws(q,b,grain,ink,high);
    if(phase>.242 && phase<.726)silk=curlOfInk(b,a.span,ink,grain,front);
    float sink=pose.w;
    float melt=b.x-1.074+1.071*sink;
    float flash=G(.476,.546,phase)*G(.737,.666,phase);
    float warm=bell(melt,.097)*flash;
    float under=bell(b.y-.044,.037)*G(-.018,.185,b.x)*G(1.32,.957,b.x)*G(.148,.282,phase);
    c*=1.-.183*under;
    float3 original=c;
    float mist=fb(float2(b.x*6.17+.84*seconds,b.y*17.471+2.6*phase));
    // Pressure wave behind the edge-on arrival. A single broken leading
    // stroke follows the actual point while the two trailing tufts fan out.
    if(phase<.366 && b.x>-.062 && b.x<1.421){
        float enter=G(.152,.218,phase)*G(.345,.251,phase);
        float grainY=n(float2(8.1*b.x+phase*12.,535.*b.y));
        float wake=abs(b.y)-(.004+.029*G(.0,.76,b.x));
        float tail=G(.0,.188,b.x)*G(1.369,.21,b.x);
        float stroke=G(.39,.753,.37*grainY+.456*mist+.23*ink);
        float crest=bell(wake+.008*(mist-.5),.0026);
        float air=G(.055,.0,wake)*G(-.068,.054,b.x);
        c=lerp(c,lampBlack,enter*tail*(air*.517+.339*stroke*bell(wake,.026)));
        c+=paper*enter*tail*(.114*air*stroke+.539*crest*stroke);
        c+=gold*enter*(.489*bell(length(b),.0099)+.072*bell(length(b),.054));
    }
    float shadow=muzzleCover*presence;
    float4 hand=spine.Load(int3(0,2,0));
    float2 nearPaw=(q+float2(.5*aspect,.5)-hand.xy)/hand.z;
    float lift=nearPaw.y+.569*nearPaw.x;
    float smoke=bell(lift+.043,.18)*G(-.148,.295,nearPaw.x);
    float charge=G(.208,.768,mist+.31*(ink-.52));
    c=lerp(c,lampBlack,smoke*charge*pose.z*.758);
    c=over(c,foot*(1.-high));
    c=over(c,silk*(1.-front));
    steel.rgb*=1.-.564*foot.a*high-.342*silk.a*front;
    steel.rgb+=steel.a*float3(1.,.407,.122)*warm*.267;
    float cloud=G(.428,.794,mist+.185*(ink-.37));
    float glint=bell(b.x-(1.056-1.308*G(.267,.406,phase)),.144);
    float sheen=glint*G(.175,.294,phase)*G(.51,.417,phase);
    steel.rgb+=steel.a*paper*(.049*cloud+.167*sheen*G(.006,.032,abs(b.y)));
    steel.rgb=lerp(steel.rgb,paper*steel.a,.156*cloud*G(.455,.32,phase));
    c=over(c,steel);
    float start=(.701-lair(uv).x)*.46+.266;
    float arrival=phase-start;
    float ring=exp(-max(0.,arrival)*12.74)*G(.001,.028,arrival);
    float gleam=ring*(.618+.382*cos(arrival*72.));
    float echo=G(.195,.781,Y(original))*gleam;
    c=lerp(c,original+gold*echo*.398,shadow);
    c=over(c,foot*high);
    c=over(c,silk*front);
    float ash=fb(float2(b.x*7.315+phase*5.21,b.y*24.725+7.1*phase));
    float rise=G(.424,.809,ash+.23*(ink-.52));
    float veil=bell(b.y-.192+.096*sink, .099);
    c=lerp(c,paper,veil*rise*.344*G(.313,.476,phase)*G(.668,.526,phase)*G(.216,.773,b.x));
    float heat=bell(b.y,.046)*warm;
    c+=float3(1.,.415,.18)*heat*(.123+.138*ink);
    // A red glint reflects off the black steel under the eye and travels
    // along the central ridge. Nothing is drawn across the dragon's face.
    float2 pupil=weapon(a,bone(2).xy);
    float catchLight=G(.374,.539,phase)*G(.739,.702,phase);
    float contactX=lerp(clamp(pupil.x,.36,.78),.124,G(.526,.681,phase));
    float2 at=b-float2(contactX,-.004);
    float reflected=bell(at.x,.084)*bell(at.y,.0161);
    float wire=bell(at.x,.196)*bell(at.y+.017*at.x,.0017);
    float head=bell(length(at*float2(.527,1.)),.0064);
    c+=catchLight*(float3(1.,.116,.01)*(.417*reflected+.523*wire)+gold*.677*head);
    // The tiny moving eyeshine acquires a permanent seat in the engraving.
    float2 e=b-float2(.124,-.0015);
    float fire=bell(length(e*float2(.493,1.)),.012);
    float spark=bell(e.x,.032)*bell(e.y+.144*e.x,.00145);
    float pulse=bell(length(b),.0167)+.382*bell(b.x,.082)*bell(b.y,.00169);
    float eyeBeat=G(.614,.683,phase)*(.64+.36*G(.712,.732,phase));
    c+=float3(1.,.14,.018)*(fire*.894+spark*.53)*eyeBeat;
    c+=gold*bell(length(e),.00471)*eyeBeat*.971;
    c+=gold*pulse*(.059+.271*G(.657,.741,phase));
    return c;
}
float4 rift(float2 uv,float2 q,float ink,float grain){
    float beat=.418+(phase-.762)*2.35;
    float2 target=norm(eye);
    float2 tip=float2(pinX,pinY);
    float axis=3.14159265-atan(min(clamp(.521/aspect,.153,.94),.398+.526*G(.543,1.406,aspect)));
    float2 d=rotate(q-target,-axis);
    float2 a=rotate(tip-target,-axis);
    float fromTip=d.x-a.x;
    float2 shaft=d-a;
    float front=G(.008,-.025,fromTip);
    float amp=G(.208,.351,beat);
    float peak=bell(beat-.426,.0213);
    float wash=fb(float2(d.x*3.1,d.y*17.44)+27.6);
    float hairs=fb(float2(d.x*5.94,d.y*213.)+14.);
    float fibre=n(float2(d.x*7.51,d.y*701.)+6.9);
    float strand=.493*wash+.197*ink+.208*hairs+.102*fibre;
    float variance=(.514-strand);
    float range=max(.68,.5*(abs(cos(axis))+abs(sin(axis))*aspect)+.099);
    float zone=abs(d.y)/range;
    // Behind the accelerating tip, a ragged caesura spreads. The roughness
    // vanishes at the incised edge and grows as the two ink banks recede.
    float age=beat-.435-.034*d.x;
    float spread=G(.009,.441,age);
    float air=G(.002,.054,age);
    float wake=(.013*air+.139*G(.03,.194,age)+1.227*spread);
    float fibreEdge=zone+variance*(.574*spread+.087*air)+.149*spread*(ink-.48);
    float edge=fibreEdge-wake;
    float opened=G(.018+.088*spread,-.006-.098*spread,edge)*air;
    float3 under=0;
    float3 whole=0;
    float presence=0.,muzzleCover=0.;
    float4 hair=0.;
    [branch]if(opened>.001)under=clearing(uv,q,ink,grain);
    [branch]if(opened<.999){
        // The close-up persists through the entire approach of the sword.
        // Pass one bank of cloud through the cheek and let the eye go last.
        float2 e0=(q-bone(2).xy)/bone(2).z;
        float close=G(.417,.702,phase);
        float bankDrift=fb(float2(6.6*d.x+1.741*close,14.*d.y-.943*close));
        float eyeFold=bell(length(e0),.263)*G(.823,.771,phase);
        float crossfade=phase+.028*abs(d.y)+.041*(ink-.531)+.088*(bankDrift-.493)
                         +.032*(wash-.499)-.035*eyeFold;
        float carry=G(.733,.822,crossfade);
        presence=1.-carry;
        if(carry<1.){
            whole=manifestation(uv,q,ink,grain,muzzleCover,hair);
        }
        if(carry>0.){
            float3 cloud=gap.SampleLevel(clampSampler,plate.xy+uv*plate.zw,0).rgb;
            float veil=fb(float2(d.x*2.84,d.y*5.47)+float2(-1.,.481)*seconds);
            float edge=G(.071,.377,abs(d.y)/(1.+.367*aspect));
            cloud*=.521+.169*ink+.251*veil+.15*G(.732,.798,phase);
            float vapour=G(.262,.851,veil+.134*(wash-.5));
            cloud=lerp(cloud,lerp(float3(.223,.196,.168),paper,ink),.296*vapour);
            cloud=lerp(cloud,lampBlack,(.197*edge+.088)*G(.26,.824,veil));
            whole=lerp(whole,cloud,carry);
        }
        float stream=bell(crossfade-.753,.032)*G(.439,.663,phase);
        whole=lerp(whole,lampBlack,.617*stream*(.383+.682*wash));
    }
    float3 c=lerp(whole,under,opened);
    float dry=G(.19,.82,hairs+.08*grain);
    float seam=G(.142,.027,edge)*G(-.032,.026,edge)*air;
    c=lerp(c,lampBlack,seam*G(.006,.213,spread+.081)*(.64+.446*wash));
    // Separate bristle tufts. Ratios of dry to wet change along the stroke.
    float bristle=G(.368,.78,hairs+.263*(fibre-.518));
    float curl=G(.027,.002,abs(edge+.016))+.64*G(.007,.001,abs(edge+.058));
    c=lerp(c,lampBlack,curl*air*bristle*.862);
    float glimmer=G(.579,.911,hairs+.313*grain)*G(.055,.0,abs(edge-.013));
    c=lerp(c,paper,.842*air*glimmer);
    // Contact is a held drawing, followed by a very brief ink silhouette.
    // Only the corridor around the sword changes value, never a white frame.
    float snap=G(.408,.429,beat)*G(.486,.45,beat);
    float light=G(.507,.18,zone)*snap*(.638+.29*wash);
    float3 action=lerp(lampBlack,paper,G(.29,.687,Y(c)));
    c=lerp(c,action,light);
    float stroke=bell(edge,.036)*air*(1.-spread);
    c+=gold*stroke*.33*(.67+.6*grain);
    float thrust=amp*G(.465,.419,beat)*G(.724,.75,phase);
    // The fast travelling tip has a compressed lens of air. It leaves a
    // tapering streak in a single direction, with no duplicated blade.
    if(beat>.171 && beat<.584){
        float reach=G(.005,-.314,shaft.x);
        float shock=abs(shaft.y)-reach*(.053+.034*wash+.077*speed);
        float tail=G(-1.284,-.886,shaft.x/scale);
        float plume=G(.042,-.08,shock)*front*thrust*tail;
        c=lerp(c,lampBlack,plume*(.331+.517*dry));
        c+=float3(.898,.242,.089)*G(.018,.001,abs(d.y))*front*thrust*(.274+.537*bristle)*tail;
        float lip=bell(shock,.002+.003*wash)*G(-1.8,-.48,shaft.x)*front*G(.722,.74,phase);
        c+=paper*lip*dry*speed*.45;
    }
    float cut=G(.412,.434,beat)*G(.457,.433,beat)*G(.054,-.014,fromTip);
    float core=bell(d.y,.00195+.00158*peak);
    float bloom=bell(d.y,.028);
    c+=float3(1.,.101,.025)*bloom*cut*.34;
    c+=paper*core*(.58+.27*dry)*cut;
    // Pressure turns the parallel stroke into an accelerating tapered arc.
    float arc=abs(d.y)+.043*sq(d.x+.327)-.105*(beat-.419)*3.35;
    float torn=bell(arc,.0028+.003*dry);
    c+=paper*torn*G(.742,.145,abs(d.x+.178))*bell(beat-.471,.037)*(.27+.489*hairs);
    [branch]if(phase>.122 && phase<.819)c=incarnation(c,uv,q,grain,ink,presence,muzzleCover);
    c=over(c,hair*presence*(1.-opened));
    float back=length(d+float2(.032,0.));
    float crack=bell(back,.039)*.587+bell(back,.149)*.241;
    c+=gold*crack*peak;
    c+=float3(1.,.413,.143)*peak*bell(d.x,.356)*bell(d.y,.0043);
    // Along the incision u+v stays constant, including the held frame.
    // Use the real blade axis for the opening so no second slash appears
    // as the paint clears. Only the brush fringe reaches the outer clouds.
    float xStroke=.501+.779*(uv.x-eye.x);
    float yStroke=1.017-xStroke-.928*d.y;
    float2 hitUV=float2(xStroke,yStroke);
    float3 strokePaint=impact.SampleLevel(clampSampler,hitUV,0).rgb;
    float bounds=G(.0,.127,yStroke)*G(1.,.88,yStroke)*G(1.,.955,xStroke);
    float3 border=lerp(lampBlack,c*(.532+.228*ink),.551*wash+.243*grain);
    strokePaint=lerp(border,strokePaint,bounds);
    float sweep=G(.412,.463,beat-.037*d.x)*G(.598,.491,beat-.008*d.x);
    float tear=G(.027,-.052,edge-.032+.069*(Y(strokePaint)-.49));
    float weight=sweep*(1.-tear*G(.456,.519,beat));
    float down=G(.696,.134,abs(d.y)+.308*(ink-.543));
    c=lerp(c,strokePaint,weight*(.427+.545*down));
    c+=(grain-.5)*.022;
    float inky=G(-.153,.095,contact*17.7-.226-.523*(1.-uv.x)-.191*uv.y+.492*(ink-.5));
    float outflow=G(-.167,.051,.099+fibreEdge-1.644*G(0.,1.,fade));
    return float4(saturate(c),inky*lerp(1.,outflow,G(.002,.204,fade))*G(.996,.831,fade));
}
[numthreads(8,8,1)]
void Paint(uint3 index:SV_DispatchThreadID){
    if(any(index.xy>=uint2(size)))return;
    float2 uv=(float2(index.xy)+.5)/size;
    float2 q=norm(uv);
    float mist=fb(q*float2(6.4,9.52)+4.77);
    float grain=n(q*828.);
    float4 rgba;
    [branch]if(powang>.5)rgba=rift(uv,q,mist,grain);
    else rgba=moonlit(uv,q,mist,grain);
    uint4 c=(uint4)round(255.*saturate(float4(rgba.rgb*rgba.a,rgba.a)));
    layer[index.xy]=c.b|(c.g<<8)|(c.r<<16)|(c.a<<24);
}