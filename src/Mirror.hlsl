// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Analytic 3D moon garden, reflective plane and circular pressure stroke.
// Lunar colour and elevation supplied by the NASA Scientific Visualization
// Studio CGI Moon Kit. See notices/MOON.md for data sources and credits.
cbuffer Camera : register(b0) {
    float2 res; float phase; float clockTime;
    float fade; float turn; float strokeTime; float local;
    float brush; float aspect; float joined; float drift;
    float horizon; float moonY; float moonR; float focal;
    float4 reserved0; float4 reserved1;
    float4 body[11];
};
Texture2D<float4> albedo:register(t0);
Texture2D<float> altitude:register(t1);
Texture2D<float4> grain:register(t2);
Texture2D<float4> hdr:register(t5);
SamplerState repeatSampler:register(s0);
SamplerState clampSampler:register(s1);
RWTexture2D<float4> energy:register(u0);
RWTexture2D<uint> outputFrame:register(u1);
static const float3 eye=float3(0.,1.07,0.);
static const float PI=3.14159265;
static const float TAU=6.28318531;
static const float3 ICE=float3(.55,.83,1);
static const float3 AZURE=float3(.06,.46,1);
float sq(float a){return a*a;}
float band(float a,float width){return exp2(-sq(a/width));}
float ramp(float a,float b,float c){
    float u=saturate((c-a)/(b-a));
    return u*u*(3.-2.*u);
}
float2 rot(float2 p,float theta){
    float s,c;sincos(theta,s,c);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}
float n(float2 p){return grain.SampleLevel(repeatSampler,p/256.,0).x;}
float4 n4(float2 p){return grain.SampleLevel(repeatSampler,p/256.,0);}
float fbm(float2 p){
    float v=n(p)*.54;
    p=rot(p,.65)*2.1+14.6;v+=n(p)*.269;
    p=rot(p,.65)*2.08+6.1;v+=n(p)*.132;
    p=rot(p,.65)*2.09+3.7;v+=n(p)*.059;
    return v;
}
float2 centered(float2 uv){return (uv-.5)*float2(aspect,1.)/min(aspect,1.);}


// Star-trails in angular space. Long, fading arcs leave ample negative space.
float trace(float r,float theta,float rate,float shift,float thickness){
    float j=floor(r*rate),fr=frac(r*rate);
    float4 seed=grain.SampleLevel(repeatSampler,(float2(j+4.5,13.5+shift))/256.,0);
    float offset=fr-.17-seed.r*.66;
    float theta0=frac(theta-seed.b+clockTime*(.002+.0045*seed.a));
    float along=abs(theta0-.50)/(.013+seed.g*seed.g*.048);
    float bodyLine=ramp(1.075,.28,along);
    bodyLine*=.64+.36*n(float2(theta0*88.,j*2.73+shift));
    float aa=max(.019,rate/res.y);
    float core=band(offset,max(thickness,aa))*(thickness/max(thickness,aa));
    return (.92*core+.031*band(offset,.135))*bodyLine*(.11+1.95*seed.a*seed.a);
}
float3 sky(float3 rd){
    float3 axis=normalize(body[0].xyz-eye+float3(.1,-1.33,.0));
    float3 right=normalize(cross(float3(0,1,0),axis));
    float3 above=cross(axis,right);
    float2 s=float2(dot(rd,right),dot(rd,above));
    float theta=atan2(s.y,s.x)/TAU,r=length(s);
    float2 cloud=rot(s,.55*r+clockTime*.006);
    float noise=fbm(cloud*float2(3.1,5.85)+clockTime*.02);
    float sheer=fbm(rot(cloud,.87+.48*noise)*float2(4.,23.)+noise*.78);
    float dust=ramp(.43,.82,sheer*.46+noise*.54);
    float nebula=pow(saturate(.65*noise+.6*sheer),4);
    float3 color=float3(.0007,.0018,.0043)*(.67+1.6*noise);
    color+=float3(.0049,.010,.022)*(nebula+dust*.69);
    color+=float3(.003,.008,.017)*band(r,.42)*(.6+sheer);
    color+=float3(.009,.032,.071)*band(rd.y,.038)*(.64+.47*noise);
    // Eccentric currents around the moon wrap around the viewer.
    float a=1.42*asin(r*.92)+.005*s.y;
    float speed=trace(a,theta,71.,0,.036)+trace(a,theta,123.,3,.062)*.61;
    speed+=trace(a+.02*s.y,theta,223.,9,.087)*.24;
    speed*=ramp(.156,.318,r)*ramp(.005,.106,rd.y);
    color+=float3(.19,.29,.46)*speed*(.36+.79*sheer);
    float sail=band(r+.015*noise,.014)*.01;
    return color+sail*ICE;
}
float2 uvSphere(float3 nrm){
    return float2(.5+atan2(nrm.x,-nrm.z)/TAU,.5-asin(clamp(nrm.y,-.999999,.999999))/PI);
}
float3 stone(float3 normal,float3 rd,float3 center,int index,float size){
    float3 coord=normal;
    coord.xy=rot(coord.xy,index*.35+.16);
    coord.xz=rot(coord.xz,-.17+index*2.43+.007*clockTime);
    float2 uv=uvSphere(coord);
    float a=dot(albedo.SampleLevel(repeatSampler,uv,0).rgb,float3(.299,.587,.114));
    float relief=altitude.SampleLevel(repeatSampler,uv,0);
    float2 texel=float2(1./1440.,1./720.);
    float sx=altitude.SampleLevel(repeatSampler,uv+float2(texel.x,0),0)-altitude.SampleLevel(repeatSampler,uv-float2(texel.x,0),0);
    float sy=altitude.SampleLevel(repeatSampler,uv+float2(0,texel.y),0)-altitude.SampleLevel(repeatSampler,uv-float2(0,texel.y),0);
    float3 tx=normalize(cross(float3(0,1,0),normal)+float3(.0001,0,0));
    float3 ty=cross(normal,tx);
    float3 perturbed=normalize(normal+(-tx*sx+ty*sy)*1.73);
    float facing=saturate(dot(normal,-rd));
    float rim=pow(1.-facing,2.39);
    float maria=ramp(.36,.902,a);
    float thin=band(facing,.186);
    float shade=.835+.165*ramp(.03,.58,relief);
    float3 moon;
    if(index==0){
        float surface=.155+.72*maria;
        float3 glow=lerp(float3(.058,.14,.31),float3(.872,1.284,1.64),maria);
        float key=saturate(.55+dot(perturbed,normalize(float3(-.24,-.82,-.39)))*.54);
        moon=glow*surface*shade*(.19+.78*key*key);
        moon+=float3(.194,.42,.75)*pow(1.-facing,1.55);
        moon+=ICE*(.66*rim+2.74*thin)*(1.4-.44*normal.y);
        moon+=float3(.48,.84,1.11)*pow(saturate(-normal.y),5.1)*1.16;
    }else{
        float3 toLight=normalize(body[0].xyz-center);
        float direct=dot(normalize(toLight-float3(.19,0,.32)),perturbed);
        float diffuse=saturate((direct+.15)/1.12);
        float earthLight=pow(saturate(.43-perturbed.y*.47),3.1);
        float wide=saturate(.34+dot(normal,toLight)*.81);
        float3 rock=lerp(float3(.071,.152,.263),float3(.61,.885,1.04),maria)*shade;
        moon=rock*(.091+diffuse*(.59+diffuse*.83))+rock*float3(.16,.46,.74)*earthLight*.46;
        moon+=ICE*(.058*rim+wide*rim*1.86+thin*(.31+wide*2.11));
    }
    return moon;
}
float3 environment(float3 ro,float3 rd,float stop,out bool opaque){
    float depth=stop;
    float3 haze=0;
    int hit=-1;
    float softness=0;
    [unroll] for(int i=0;i<11;i++){
        float3 v=body[i].xyz-ro;
        float radius=body[i].w;
        float along=dot(rd,v);
        float d2=max(0.,dot(v,v)-along*along);
        float dist=sqrt(d2);
        float gap=dist-radius;
        float feather=max(.0001,along/res.y/focal);
        if(along>0 && gap<feather){
            float z=along-sqrt(max(0.,radius*radius-d2));
            if(z>0 && z<depth){
                depth=z;hit=i;
                softness=ramp(feather,-feather,gap);
            }
        }
        float x=max(0.,gap)/radius;
        float atmosphere=i==0?.99:.59;
        float fog=(.18*exp2(-13.3*x)+.024*exp2(-3.75*x)+.918*exp2(-97.*x))*atmosphere;
        float horizon=ramp(-.01,.31,along/radius);
        haze+=float3(.32,.585,.93)*fog*horizon*ramp(-.046,0.,gap/radius);
    }
    opaque=hit>=0;
    if(!opaque && stop<9999.)return 0;
    float3 skyColor=sky(rd);
    float3 color=skyColor+haze;
    [branch] if(hit>=0){
        float3 center=body[hit].xyz;
        float3 norm=normalize(ro+depth*rd-center);
        float3 value=stone(norm,rd,center,hit,body[hit].w);
        float air=1.-exp2(-depth*.004);
        value=lerp(value,skyColor*.38+float3(.08,.17,.27),air);
        color=lerp(color,value,softness);
    }
    return color;
}

float3 sea(float3 ro,float3 rd){
    float d=-ro.y/min(-.00001,rd.y);
    float3 meet=ro+rd*d;
    float2 p=meet.xz;
    float2 at=p-float2(-.64,6.);
    float r=length(at);
    float waveTime=clockTime*.38;
    float distanceFilter=ramp(60,9,d);
    float2 slow=n4(rot(p,.32)*float2(.86,1.47)+float2(.143,-.193)*waveTime).xy-.5;
    float2 a=n4(p*float2(.91,6.3)+float2(.63,1.8)*waveTime+slow).xy-.5;
    float2 b=n4(rot(p,.09)*float2(4.6,27.34)-float2(2.,3.5)*waveTime+slow*2.).xy-.5;
    float2 c=n4(rot(p,-.16)*float2(10.,85.)+float2(2.,6.71)*waveTime+slow*3.).xy-.5;
    float2 wave=slow*.019+a*.024+b*.017+c*.008;
    float arc=r-3.1-.92*clockTime;
    wave+=.028*at/max(.001,r)*sin(arc*3.8)*band(arc,3.51);
    wave+=.016*at/max(.001,r)*sin(r*2.98-6.*waveTime);
    wave*=lerp(.16,1.,distanceFilter);
    wave.y*=1.44;
    float3 norm=normalize(float3(wave.x,1.,wave.y));
    float3 reflectRay=reflect(rd,norm);
    reflectRay.y=max(.00001,reflectRay.y);
    bool h;float3 mirror=environment(meet,normalize(reflectRay),10000.,h);
    float facing=saturate(-dot(rd,norm));
    float fresnel=.46+.54*pow(1.-facing,4.);
    float3 water=float3(.0017,.008,.022)*(1.3-.91*distanceFilter);
    float3 color=water+mirror*float3(.44,.69,.84)*fresnel;
    float back=dot(normalize(rd.xz),normalize(body[0].xz-ro.xz));
    float path=1.-back+wave.x*.063;
    float trail=band(path,.0032+.015*distanceFilter);
    float sparkle=ramp(-.009,.048,wave.y);
    color+=float3(.014,.057,.104)*trail*(1.4+1.1*a.x);
    color+=ICE*trail*pow(sparkle,6.1)*1.25;
    color+=float3(.029,.16,.28)*band(arc,.071);
    return color;
}
float3 world(float2 uv){
    float2 q=(uv-.5)*float2(aspect,-1.);
    // A shifted stereographic lens maps spheres to exact circles, even at
    // the edge of an ultrawide display. A vertical shift levels the water.
    q=(q+float2(0.,horizon-.5))/focal;
    float k=.25*dot(q,q);
    float3 rd=float3(q,1.-k)/(1.+k);
    float boundary=rd.y>=0?10000.:min(9998.,-eye.y/rd.y);
    bool hit;
    float3 col=environment(eye,rd,boundary,hit);
    if(hit)return col;
    [branch] if(rd.y<0)col=sea(eye,rd);
    float mist=fbm(float2(rd.x*3.6-.18*clockTime,rd.y*34.+rd.x*.86));
    float fog=band(rd.y,.021+.02*mist)*(.3+.67*mist);
    col=lerp(col,float3(.011,.054,.105),band(rd.y,.004));
    col+=float3(.009,.039,.061)*fog;
    return col;
}

// Aligned anisotropic brush fibres. Sampling on a folded cylinder keeps
// the pigment field continuous across the nine o'clock contact seam.
float fibre(float2 axis,float d,float grainX,float grainY,float seed){
    float2 w=axis*(grainX*.72);
    float2 a=float2(w.x+seed+1.85*d,w.y*.34+d*grainY);
    float2 b=float2(w.y-.18*seed+3.42*d,-w.x*.25+d*grainY-.4);
    return lerp(n(a),n(b),axis.x*axis.x);
}
float4 cut(float2 q){
    float u=ramp(joined,.708,phase);
    float planeZ=1.-.043*u;
    float size=lerp(.246,.275,brush);
    float2 pos=q*planeZ/size;
    float r=max(.0001,length(pos)),delta=r-1.;
    float2 dir=pos/r;
    float smoothPen=ramp(0.,.035,phase);
    float angle=frac(atan2(-dir.y,-dir.x)/TAU+1.);
    float gap=turn-angle;
    float dry=ramp(.109,.76,turn);
    float sweep=ramp(-.003,.034,angle)*ramp(-.003,.052,gap);
    float close=ramp(.937,.9995,turn);
    float field=lerp(sweep,1.,close);
    float wake=ramp(-.009,.055,gap)*ramp(.49,.059,gap);
    float2 tip=-float2(cos(TAU*turn),sin(TAU*turn));
    float2 tangent=float2(-tip.y,tip.x);
    float ahead=dot(pos-tip,tangent);
    float across=dot(pos-tip,tip);
    float leading=length(pos-tip);
    float slit=.127*(1.-brush);
    float blade=band(across+.14*ahead,.004+.017*saturate(-ahead*5.))*band(ahead+slit+.034,.16);
    float beat=band(phase-joined,.029);
    float intensity=1.+.115*beat;
    float2 twist=rot(dir,-delta*.72-delta*delta*.72+clockTime*.34);
    float scale=1.+.21*sin(angle*3.*TAU+.4)+.118*sin(angle*7.*TAU+2.);
    float push=.052*(wake+.6*dry+.62*beat);
    float slow=fibre(twist,delta,4.32,3.43,2.35+clockTime*.26)-.5;
    float blister=fibre(twist,delta,13.,9.,35.+clockTime*.51)-.5;
    float edgeWarp=(slow*.112+blister*.065)*smoothstep(.015,.235,abs(delta));
    float brushD=delta+edgeWarp;
    float ribbon=fibre(twist,brushD,10.93,47.,19.+clockTime*.45);
    float hair=fibre(twist,brushD,24.,147.,37.+clockTime*.28);
    float speed=fibre(twist,brushD,40.,264.,49.+clockTime*.44);
    float absorb=fibre(twist,brushD,7.,31.,2.7+clockTime*.75);
    float folded=delta+.042*slow+.015*blister;
    float lean=brushD-.036*absorb+.018;
    float pressure=(.153*scale+push)*ramp(-.01,.139,max(gap,close))*
                   ramp(-.003,.074,max(angle,close));
    float pigment=abs(lean)-pressure;
    pigment+=.067*(ribbon-.50)+.024*(hair-.5)+.021*(speed-.5);
    float outer=field*ramp(.064,-.035,pigment);
    float stain=field*ramp(.22,-.05,pigment)*ramp(.12,.76,absorb+.69*slow);
    float rake=field*ramp(.132,.045,pigment)*ramp(.54,.83,ribbon+.21*(speed-.5));
    // Splitting bristles keep a filled, wet belly and tear the two edges.
    float dryInk=fibre(rot(dir,-delta*1.53+clockTime*.544),delta+slow*.086,8.4,201.,3.+clockTime*.53);
    float rimPaint=0.;
    float fly=0.;
    [unroll]for(int i=0;i<15;i++){
        float num=(float)i;
        float a=frac(angle-.2171*num+.873);
        float v=a/(.172+.088*cos(num*7.9));
        float envelope=ramp(0.,.17,v)*ramp(1.,.74,v);
        float side=(i%3==1)?-1.:1.;
        float d=side*(.025+.389*pow(saturate(v),1.75)+.119*sin(v*3.7+num*2.8));
        float noise=slow*.075+blister*.029+(speed-.5)*.013;
        float sp=band(delta-d+noise,.004+.035*envelope*envelope*(.72+.4*cos(num)));
        fly+=sp*envelope*field;
        rimPaint+=band(delta-d+noise-.008,.0017+.006*envelope)*envelope*field;
    }
    float coverage=saturate(outer+.68*stain+.947*rake+1.55*fly);
    float dark=band(lean+.052,.076);
    float swash=pow(saturate(ribbon*.53+hair*.22+speed*.08+.33*absorb+.18*slow),2);
    float3 ink=lerp(float3(.00022,.002,.025),float3(.001,.022,.206),.71+slow*.48);
    ink=lerp(ink,float3(.001,.006,.029),saturate(.66*rake+.33*dark+.77*fly));
    ink+=float3(.0007,.055,.437)*swash*(.16+2.*absorb+1.2*wake);
    ink*=.47+.69*outer;
    ink+=float3(.002,.047,.318)*pow(saturate(1.-ribbon),5.)*2.;
    ink*=lerp(1.-.79*saturate(fly),1.11,outer);
    ink*=.45+1.08*dryInk;
    ink+=float3(.039,.15,.37)*rimPaint*pow(dryInk,2.);
    float lumen=band(folded,.059)*(1.+wake*1.46)+band(folded,.019)*.36;
    float crack=band(folded-.035,.0038)+band(folded+.029-.051*absorb,.0054)*.76;
    float core=band(delta+.021*slow+.006*blister,.006+.011*wake+.005*hair);
    float lineGate=ramp(-.002,.009,gap)*ramp(-.001,.018,angle);
    lineGate=lerp(lineGate,1.,close);
    ink+=(float3(.006,.15,.64)*lumen+float3(.11,.38,.82)*crack*absorb+
         float3(.74,1.37,2.04)*core*(.97+.79*wake))*lineGate;
    float edge=band(delta,.054)*1.69*lineGate;
    coverage=max(coverage,saturate(edge));
    // Cool backlight, tip and narrow tangential blade. No point sprites.
    float strike=(1.-ramp(joined-.007,joined+.039,phase))*ramp(.213,.072,ahead);
    float focus=band(leading,.162)*strike;
    float splash=band(leading,.392)*strike;
    float shank=band(across+.031*ahead+.21*ahead*ahead,.012)*band(ahead+.12,.205)*strike;
    blade*=strike;
    ink+=float3(.152,.844,1.51)*focus*.94+.087*AZURE*splash;
    ink+=(ICE*2.75+1.45)*(blade+.86*shank);
    coverage=max(coverage,saturate(.56*splash+focus+(blade+.86*shank)*3.));
    float fall=saturate((r-.85)*1.6);
    float wash=fbm(pos*2.95+rot(pos,clockTime*.279)*.62);
    float mist=band(r,.98+.35*wash);
    float diffuse=band(delta,.48)*(.48+wash);
    float alpha=saturate((.54*mist+.37*diffuse)*dry+.19*splash);
    float3 bg=float3(.003,.014,.039)+float3(.007,.031,.092)*(wash*.73+diffuse*.37);
    bg+=float3(.021,.17,.42)*(lineGate*band(delta,.18)+.5*splash);
    float born=ramp(joined-.144,joined+.008,phase);
    float shell=ramp(1.59,.64,r+slow*.35)*born;
    float paper=born*ramp(1.57,.81,r+slow*.31);
    float3 silver=lerp(float3(.055,.184,.33),float3(.58,.85,1.14),saturate(wash+slow*.27+.159));
    bg=lerp(bg,silver*ramp(.18,1.04,born),paper);
    alpha=max(alpha,.923*shell);
    float current=ramp(.66,.762,turn);
    float pool=band(pos.y-1.024,.08+.04*abs(pos.x))*band(pos.x,1.26)*current;
    float rip=n(float2(pos.x*7.,pos.y*129.-clockTime*2.));
    bg+=float3(.034,.164,.356)*pool*(rip+.54);
    bg+=float3(.23,1.14,2.16)*band(pos.y-1.,.004+.006*rip)*pool;
    alpha=saturate(alpha+pool*.79);
    alpha*=ramp(2.167,1.44,r);
    float lum=coverage+alpha*(1.-coverage);
    float3 color=(ink*coverage+bg*alpha*(1.-coverage))/max(.0001,lum);
    float leave=1.-ramp(.518,.716,phase);
    return float4(color*intensity,lum*smoothPen*leave);
}
[numthreads(8,8,1)]
void Scene(uint3 id:SV_DispatchThreadID){
    if(any(id.xy>=uint2(res)))return;
    float2 uv=(float2(id.xy)+.5)/res;
    float2 q=centered(uv);
    float4 paint=0;
    [branch] if(phase<.716)paint=cut(q);
    // A fixed circular aperture opens into a broad silver wash. All
    // geometry behind it is already at the final viewing distance.
    if(phase>joined){
        float enter=ramp(joined,.639,phase);
        float reach=ramp(joined+.065,.855,phase);
        float field=ramp(joined+.087,.827,phase);
        float edge=fbm(q*float2(3.2,7.3)+float2(11.,1.4))-.5;
        float radius=length(q*float2(1.-.51*reach,1.));
        float spread=.234+.53*reach;
        float silk=ramp(spread+.05+.134*reach,spread-.055-.118*reach,radius+edge*.064);
        float reveal=enter*lerp(silk,1.,field);
        [branch] if(reveal>.00001){
            float3 space=world(uv);
            float coat=paint.a*(1.-reveal);
            float alpha=reveal+coat;
            paint=float4((paint.rgb*coat+space*reveal)/max(.00001,alpha),alpha);
        }
    }
    // No radial wipe, camera impulse or change in exposure on release.
    paint.a*=1.-ramp(0.,1.,fade);
    energy[id.xy]=paint;
}
float3 tone(float3 v){
    v=max(0.,v);
    float3 z=(v*(2.51*v+.03))/(v*(2.43*v+.59)+.14);
    return sqrt(saturate(z));
}
[numthreads(8,8,1)]
void Develop(uint3 id:SV_DispatchThreadID){
    if(any(id.xy>=uint2(res)))return;
    float2 uv=(float2(id.xy)+.5)/res;
    float4 base=hdr.Load(int3(id.xy,0));
    float2 q=uv-.5;
    float vig=1.0-.57*dot(q,q);
    float3 rgb=tone(base.rgb*vig);
    // Bit-depth dither in the blue-black penumbra.
    float bayer=frac(52.982*frac(dot(float2(id.xy),float2(.06711056,.00583715))))-.5;
    rgb+=bayer/246.;
    uint4 px=(uint4)round(255.*saturate(float4(rgb*base.a,base.a)));
    outputFrame[id.xy]=px.b | (px.g<<8) | (px.r<<16) | (px.a<<24);
}
