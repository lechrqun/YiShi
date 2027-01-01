// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Moonlit lake. The eye, shore and horizon are stationary.
// Lunar colour and elevation supplied by the NASA Scientific Visualization
// Studio CGI Moon Kit. See notices/MOON.md for data sources and credits.
cbuffer Camera : register(b0) {
    float2 res; float phase; float clockTime;
    float fade; float turn; float strokeTime; float local;
    float brush; float aspect; float joined; float drift;
    float horizon;float cy;float radius;float lens;
    float eyeHeight;float cutDepth;float leafX;float leafY;
    float leafZ;float leafSpin;float leafTilt;float contact;
};
Texture2D<float4> albedo:register(t0);
Texture2D<float> altitude:register(t1);
Texture2D<float4> grain:register(t2);
Texture2D<float4> grove:register(t3);
Texture2D<float4> bristles:register(t4);
Texture2D<float4> hdr:register(t5);
SamplerState repeatSampler:register(s0);
SamplerState clampSampler:register(s1);
RWTexture2D<float4> energy:register(u0);
RWTexture2D<uint> outputFrame:register(u1);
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

// A still, hand-painted horizon is shared by the direct and reflected rays.
// The only disc in this sky is an orthographic pearl with a thin wash of
// colour from lunar albedo. Its edge vanishes under the mist over the lake.
float2 chart(float2 uv){
    return (uv-float2(.5,cy))*float2(aspect,1.)/radius;
}
float3 shoreColor(float2 uv,out float foreground){
    float2 st=float2(.5+(uv.x-.5)*lerp(.69,1.,ramp(.53,1.61,aspect)),.948*uv.y/horizon);
    float3 art=grove.SampleLevel(clampSampler,st,0).rgb;
    float warm=ramp(-.052,.086,art.r-art.b)*ramp(.11,.31,art.r);
    foreground=max(warm,ramp(.146,.044,art.b))*ramp(.45,.11,abs(.38-uv.y))+
               ramp(.24,.475,abs(uv.x-.5));
    foreground=saturate(foreground);
    // Keep a little silver in the blue shadows and a warm rim in the canopy.
    float3 s=art*art;
    float3 base=s*(float3(.51,.52,.58)+s*float3(.57,.44,.44));
    base+=float3(.00085,.0016,.0047);
    return base+float3(.127,.050,.008)*warm*s.r;
}
float3 pearl(float2 m,float r){
    float z=sqrt(saturate(1.-sq(r)));
    float2 tex=float2(.5+atan2(m.x,max(.0001,z))/TAU,.5+asin(clamp(m.y,-1.,1.))/PI);
    float a=albedo.SampleLevel(clampSampler,tex,0).r;
    float h=altitude.SampleLevel(clampSampler,tex,0).r;
    float h1=altitude.SampleLevel(clampSampler,tex+float2(.00138,-.00277),0).r;
    float brushwork=fbm(m*3.4);
    float wash=ramp(.405,.94,a+.31*(brushwork-.5)+.39*(h-h1));
    float3 ivory=lerp(float3(.284,.682,1.14),float3(1.82,1.99,2.03),wash);
    ivory*=.89+.22*brushwork+.091*(1.-m.y);
    float silk=ramp(.52,1.,r);
    return lerp(ivory,float3(1.31,1.71,1.77),silk*.32)+float3(.45,.49,.56)*band(r-.986,.032);
}
float3 heavens(float2 uv){
    float nearMask;
    float3 col=shoreColor(uv,nearMask);
    float2 m=chart(uv);
    float r=length(m);
    float rise=ramp(joined-.073,.605,phase);
    float glow=band(r,1.54)+.224*band(r-1.,.232);
    float gauze=(1.-nearMask*.83);
    col+=float3(.032,.122,.194)*glow*gauze*(.34+.91*rise);
    col+=float3(.098,.289,.39)*band(r-.985,.124)*rise*gauze;
    float layer=.0;
    [branch] if(r<1.03 && rise>.0001){
        float edge=max(.002,1.25/(res.y*radius));
        layer=ramp(1.+edge,1.-edge,r)*rise*(1.-nearMask);
        col=lerp(col,pearl(m,r),layer);
    }
    // Crossing fragments of stratus and two low, wind-driven banks of mist.
    float2 k=float2((uv.x-.5)*aspect,horizon-uv.y);
    float f=clockTime*.226;
    float driftY=k.y-.033*sin(k.x*3.73+f*2.1)-.079*k.x;
    float mist=fbm(float2(k.x*4.47-f,driftY*24.));
    float pen=n(float2(k.x*6.42-f*1.32,driftY*68.-f));
    float op=ramp(.43,.728,.88*mist+.12*pen);
    float swath=band(driftY-.125,.063)+.681*band(driftY-.405,.054);
    float shroud=saturate(swath*op)*(.27+.578*layer)*gauze;
    col=lerp(col,float3(.035,.125,.233)+float3(.114,.327,.478)*glow,shroud);
    float wake=fbm(float2(k.x*5.12+f*1.42,k.y*35.+mist*1.56));
    float low=ramp(-.015,.949,wake)*band(k.y,.048+.086*mist)*(.92-.46*nearMask);
    float3 fog=float3(.039,.143,.28)+float3(.17,.34,.41)*glow+float3(.26,.38,.41)*band(k.x,.17);
    col=lerp(col,fog,saturate(low*(.94+.49*layer)));
    col+=float3(.052,.192,.268)*band(k.y,.008+.007*wake)*band(k.x,.67);
    return col;
}

// Intersect a wind-tossed fan with either the view ray or its reflection.
// A hooked petiole, two lobes and radial veins identify the ginkgo leaf.
float3 leaf(float3 color,float3 ro,float3 rd){
    float3 center=float3(leafX,leafY,leafZ);
    float3 d=center-ro;
    if(phase<.319 || dot(rd,d)<0 || length(cross(rd,d))>.38)return color;
    float ss,cs,st,ct;sincos(leafSpin,ss,cs);sincos(leafTilt,st,ct);
    float3 u=float3(cs,0.,ss);
    float3 v=float3(-ss*ct,st,cs*ct);
    float3 normal=cross(u,v);
    float denom=dot(normal,rd);
    if(abs(denom)<.015)return color;
    float ray=dot(normal,d)/denom;
    float3 rel=rd*ray-d;
    float2 g=float2(dot(rel,u),dot(rel,v))/.187;
    g.y+=.42;
    float a=atan2(g.x,g.y);
    float vein=cos(a*33.+sin(a*8.)+.47*g.y);
    float len=length(g);
    float frill=.025*vein+.029*cos(a*13.)+.039*sin(a*7.)+.07*cos(a*4.);
    float outer=1.046+frill-.329*band(a,.105);
    float edge=max(len-outer,abs(a)-1.274+.17*len-.063*sin(len*5.));
    float stem=max(abs(g.x+.209*sq(g.y))-.026,abs(g.y+.317)-.366);
    float outline=min(edge,stem);
    float aa=min(.16,.86*ray/(res.y*lens*.187));
    float alpha=ramp(aa,-aa,outline)*ramp(.318,.398,phase);
    float light=.72+.68*abs(dot(normal,normalize(float3(-1.,1.,.36))));
    float3 ochre=lerp(float3(.218,.057,.007),float3(1.317,.686,.083),saturate(.23+.65*len+.094*vein+.137*sign(g.x)));
    float3 gold=ochre*light+float3(.59,.34,.093)*band(edge,.047)*ramp(-.15,.2,g.y);
    if(ro.y<.1)gold*=.62;
    return lerp(color,gold,alpha);
}

// Intersect the viewing ray with y=0, perturb the surface normal, then
// trace the reflected ray back through the same atmosphere. Limit fine wave
// frequencies with distance so the far shore remains steady at preview size.
float3 lake(float2 uv,float3 rd){
    float2 p=rd.xz*(eyeHeight/max(.0001,-rd.y));
    float z=p.y;
    float t=clockTime;
    float detail=ramp(38.,5.,z);
    float2 wind=float2(.205,.38)*t;
    float2 scale=float2(.72,3.72);
    float4 low=n4(p*scale*.32-wind*.54)-.5;
    float4 mid=n4(p*scale+wind+low.xz*.72)-.5;
    float4 high=n4(p*scale*2.61+mid.xz*.94-wind*1.65)-.5;
    float4 cap=n4(p*float2(5.1,23.6)+low.xz+wind*2.69)-.5;
    float2 slope=(.68*low.xy+.82*mid.zx+detail*(.72*high.zw+.37*cap.xy))*float2(.069,.134);
    slope*=.21+.98*detail;
    float2 q=p-float2(0.,cutDepth);
    float r=length(q);
    float age=phase-.2516;
    float leading=11.42*age+.52*age*age;
    float k=r-leading;
    float alive=ramp(-.018,.032,age)*(1.-ramp(.46,.818,age));
    float energy0=alive*(.63*band(k,.413)+.48*band(k+1.04,.76)+.21*band(k+2.03,.897));
    slope+=q/max(r,.001)*energy0*.093*sin(k*9.72+.23*sin(r*4.));
    float2 v=p-float2(leafX,leafZ);
    float distance=length(v);
    float phi=distance-max(0.,contact)*2.83;
    float drop=ramp(0.,.041,contact)*(1.-ramp(.29,1.,contact));
    float ring=drop*(band(phi,.132)+.41*band(phi+.314,.131));
    slope+=v/max(distance,.001)*.063*ring*sin(18.*phi);
    float3 re=reflect(rd,normalize(float3(slope.x,1.,slope.y)));
    float2 sampleUV=float2(.5+lens*re.x/(max(.10,re.z)*aspect),horizon-lens*abs(re.y)/max(.10,re.z));
    float3 reflected=heavens(sampleUV);
    [branch] if(phase>.315 && z<24.)
        reflected=leaf(reflected,float3(p.x,0,p.y),re);
    float along=horizon-uv.y;
    float x=(uv.x-.5)*aspect;
    float path=band(x+mid.w*.038,.196+.21*abs(along));
    float power=ramp(.321,.65,phase);
    float glass=.135+.514*ramp(3.,30.,z);
    float3 body=float3(.002,.019,.056)+float3(.019,.068,.101)*path*power;
    float3 color=lerp(body,reflected,glass);
    float crest=ramp(.16,.49,.74*mid.y+.61*high.z+.48*cap.y+.36*low.w);
    color+=float3(.039,.117,.19)*crest*(.24+path*.61);
    float gleam=band(slope.y+.011,.014)*band(x+.09*high.x,.086);
    color+=float3(.58,.847,.993)*(gleam*.86+path*.137)*power*(.23+1.72*crest);
    // The sword and the falling leaf touch different parts of the same lake.
    float bladeWater=alive*(band(k,.047)+.61*band(k+.442,.038)+.285*band(k+1.075,.096));
    float penumbra=alive*band(r,.8)*band(phase-.275,.089);
    float leafWater=drop*(band(phi,.031)+.43*band(phi+.331,.026));
    color+=float3(.118,.588,1.14)*(bladeWater*(.37+crest)+.63*energy0+penumbra*1.94);
    color+=float3(.18,.341,.34)*leafWater*(.51+crest);
    color+=float3(.062,.181,.21)*band(along,.014)*band(x,.61);
    return color;
}
float3 sceneAt(float2 uv){
    float3 rd=normalize(float3((uv.x-.5)*aspect,horizon-uv.y,lens));
    float3 color;
    [branch] if(uv.y>horizon)color=lake(uv,rd);
    else color=heavens(uv);
    return leaf(color,float3(0,eyeHeight,0),rd);
}

// The bristle sample is a dry pigment-density map. It stays fixed in pen
// coordinates. Arrival time, soaked paper, ink transport and wet highlights
// vary independently. The leading edge travels counter-clockwise from noon.
float paperInk(float2 st){
    float l=bristles.SampleLevel(clampSampler,st,0).r;
    return saturate((.968-l)*1.135);
}
float4 cut(float2 q){
    float r=length(q);
    float d=r-1.;
    if(abs(d)>.589)return 0;
    float aa=max(.00088,.61/(radius*res.y));
    float2 dir=q/r;
    float a=frac(atan2(-dir.y,-dir.x)/TAU+1.);
    float g=turn-a;
    float2 tip=-float2(cos(turn*TAU),sin(turn*TAU));
    float2 along=float2(-tip.y,tip.x);
    float2 xy=float2(dot(q-tip,along),dot(q-tip,tip));
    float awake=ramp(.0,.043,phase);
    float close=ramp(.953,1.,turn);
    float after=ramp(joined-.011,joined+.075,phase);
    float pulse=band(phase-joined,.03);
    float2 st=.5+q.yx*.388;
    float wet=paperInk(st);
    float2 p=q*6.5;
    float2 fibre=n4(q*132.+15.6).xz-.5;
    float2 eddy=n4(p*.713+3.79).wy-.5;
    float tide=fbm(p+1.57*eddy+float2(.117,.239)*clockTime)-.5;
    float thread=fbm(q*26.+tide*1.62+eddy)-.5;
    float2 tangent=float2(-dir.y,dir.x);
    float pressure=.165-.062*dir.y-.021*dir.x;
    float thickness=d/pressure;
    float resistance=.032*sq(thickness)+.029*thread+.008*fibre.x+.027*tide;
    float touch=g-resistance+.024;
    float first=ramp(-.029,.028,a);
    float gate=lerp(first*ramp(.0,.037,touch),1.,close);
    float age=lerp(saturate(g),.53,close);
    float bleed=ramp(.006,.146,age);
    float fresh=ramp(-.001,.052,g)*ramp(.29,.057,g)*(1.-after);
    float axis=dot(dir,float2(.65,.76));
    float groove=n(float2(axis*23.,d*89.+thread*.34));
    float depth=.009+bleed*(.021+.04*(.5+tide));
    float2 wick=(dir*depth+tangent*(.075*eddy.x+.04*tide))*.388;
    float2 fuzz=eddy*.015+fibre*.00089;
    float leaf1=paperInk(st+wick.yx+fuzz);
    float leaf2=paperInk(st-wick.yx*.83+fuzz.yx);
    float leaf3=paperInk(st+fuzz*2.+
                         (dir.yx*(.024+.172*bleed)*(thread+.67*tide)));
    float solvent=leaf1*.33+leaf2*.34+leaf3*.33;
    float bleedGate=gate*bleed;
    float dry=ramp(.934,.385,wet);
    float capillary=ramp(.032,.42,solvent+.39*tide+.19*thread)*saturate(solvent*1.39);
    float fullness=wet*gate;
    float tail=(.237*capillary+.093*solvent)*bleedGate;
    float wash=band(d+.03,pressure*1.36)*gate*saturate(.39+.74*tide+.57*thread);
    float ink=saturate(fullness*1.13+.42*tail+.12*wash);
    float3 soot=float3(.0011,.0023,.0056)+float3(.005,.014,.024)*saturate(dry+.46*tide+.26*thread);
    float3 dye=lerp(float3(.009,.045,.072),float3(.027,.097,.137),saturate(thread+.52));
    float backing=gate*band(d,.24)*(.186+.075*ramp(.02,.34,age));
    float alpha=saturate(ink+tail+.31*wash+backing);
    float3 col=soot*ink+dye*(tail+.31*wash+backing)*(1.-.91*ink);
    col+=float3(.22,.26,.274)*backing*(1.-ink)*(.79+tide)*ramp(.33,.22,phase);
    // Thin fissures of paper show through the wet side of the cut.
    float white=(1.-wet)*ramp(.21,.896,solvent)*ramp(.23,.917,groove)*gate;
    col+=float3(.187,.303,.329)*white;
    col+=float3(.0025,.009,.014)*ink*saturate(fibre.x+.54*thread+.072);
    alpha=saturate(alpha+white);
    // A brief highlight ripples along the still-wet side of the stroke.
    float drift=.015*dir.y-.021*dir.x+.033*dir.y*dir.x;
    float curl=d-drift+.021*tide+.014*thread;
    float slender=aa+.0019+.0032*(.5+thread);
    float light=band(curl,slender)*gate;
    float color=band(curl-.026,.103)*fresh*(.69*wet+.31*solvent)*gate;
    float fringe=band(curl+.025+.09*tide,.027+.041*groove)*fresh*gate;
    float gleam=band(curl+.073+.027*tide,aa+.003)*gate;
    col+=float3(.009,.081,.186)*color;
    col+=float3(.017,.146,.235)*fringe;
    col+=float3(.71,1.04,1.15)*(light*(.79*fresh+.041*pulse)+gleam*.238*fresh);
    alpha=max(alpha,saturate(.69*color+.42*fringe+(light+gleam)*fresh));
    // Lift into a fine silver point. A trailing dry groove breaks the
    // reflection, leaving the back of the advancing cut almost black.
    float u=xy.x;
    float blade=xy.y+.472*sq(u)+.18*sq(sq(u))-.097*u-.021;
    float reach=ramp(.19,-.068,u)*ramp(-.782,-.231,u);
    float lift=ramp(.293,.0,u)*ramp(-.688,-.251,u);
    float live=(1.-after)*awake;
    float travel=band(u,.206);
    float needle=band(blade+.0027*thread,aa+.012*reach)*lift;
    float edgeLight=band(blade+.028*lift,.0021+aa+.032*reach)*reach;
    float shadow=band(blade+.018,.049+.046*reach)*travel;
    float flash=band(blade,.123)*band(u+.096,.271);
    float slip=band(blade+.11*reach+.029*tide,.0019+aa+.011*reach)*reach*ramp(.0,.61,groove+.32);
    col+=live*(float3(.013,.086,.162)*flash+float3(.027,.146,.25)*shadow+
               float3(.153,.433,.61)*(edgeLight+.51*slip)+float3(1.73,2.15,2.32)*needle);
    alpha=max(alpha,saturate(live*(1.76*needle+edgeLight+.71*slip+.47*shadow+.19*flash)));
    // A tide of clear water lifts the pigment off the paper after contact.
    float release=ramp(.626,.468,phase+.063*tide+.032*thread-.029*dir.x);
    float leave=ramp(.574,.429,abs(d));
    return float4(col/max(.107,alpha),alpha*awake*release*leave);
}

// A low, broken glint on the lake follows the tip at the bottom of its arc.
// The mark casts its light along the rippled plane under the moving tip.
float4 strike(float2 uv){
    float2 x=float2((uv.x-.5)*aspect,uv.y-.5-radius);
    float swing=turn-.5;
    float approach=ramp(-.117,-.014,swing);
    float power=approach*ramp(.238,.016,swing);
    float width=radius*(.26+1.084*ramp(-.06,.167,swing));
    float offset=sin(swing*TAU)*radius*.72*ramp(.209,.041,swing);
    float age=phase-.2516;
    float2 localPos=float2((x.x-offset)/radius,x.y/radius);
    float ripple=n(float2(17.*localPos.x,localPos.y*78.-4.72*clockTime));
    float flank=band(x.x-offset,width);
    float spit=band(x.y-.004*(ripple-.5),.00071+.00106*ripple)*flank;
    float aura=band(x.y,.0182)*flank;
    float hot=band(x.x-offset,radius*.46)*band(x.y,.0094);
    float b=1.-ramp(.032,.204,age);
    float strength=power*saturate(spit*1.311+aura*.718+hot*.82);
    float3 light=float3(.007,.146,.49)*aura+float3(.086,.425,.84)*hot*b+float3(1.06,2.56,2.76)*spit;
    return float4(light,strength);
}

// Let the outside world arrive first. The paper bleeds from the sides and
// below the stroke. At closure a silver wash clears across both banks.
float4 world(float2 uv,float2 m){
    float2 q=uv-.5;
    float2 s=q*float2(aspect,1.);
    float t=clockTime;
    float cloth=1.,lum=0.;
    float3 light=0;
    [branch] if(phase<.666){
        float2 p=float2(s.x*4.67-.327*t,s.y*7.52);
        float2 streak=float2(n(p+3.12),n(p*.72+9.2))-.5;
        float plume=fbm(p+.94*streak);
        float fleck=fbm(p*4.32+plume*2.72+t*.154);
        float ragged=.171*(plume-.5)+.061*(fleck-.5);
        float side=.416-.281*abs(q.x)*2.-.053*abs(q.y)*2.+.023*sin(q.y*10.+q.x*7.);
        float floorTime=.251+abs(s.x)*.052+(horizon-uv.y)*.203;
        float begin=lerp(side,min(side,floorTime),ramp(horizon-.016,horizon+.08,uv.y));
        float margin=min(begin,.382)+ragged;
        float cover=phase-margin;
        cloth=max(ramp(-.071,.063,cover),ramp(.333,.428,phase));
        float baseWash=ramp(.09,.338,phase)*band(length(m),1.63)*(.87+.24*plume);
        cloth=max(cloth,baseWash)*ramp(.046,.149,phase);
        if(cloth<.001)return 0;
        float paper=band(cover+.017,.037);
        float stain=band(cover-.045,.031);
        lum=1.-ramp(.433,.632,phase+.075*plume-.036+.025*s.x);
        light=float3(paper,stain,plume);
    }
    float3 c=sceneAt(uv);
    [branch] if(phase<.666){
        float day=dot(c,float3(.213,.724,.063));
        float lakeMask=ramp(horizon-.008,horizon+.032,uv.y);
        float lifting=band(phase-.446,.105);
        float stain=ramp(.005,.311,day)*(.75+.39*light.z);
        float3 silver=lerp(float3(.002,.008,.019),float3(.665,.746,.748),stain);
        silver+=float3(.045,.074,.096)*ramp(.27,.74,light.z);
        silver*=1.-.52*lakeMask;
        silver=lerp(silver,c,.116+.319*lakeMask);
        float3 corona=band(length(m)-1.,.52)*float3(.081,.144,.172);
        c=lerp(c,silver,lum*.981);
        c+=lum*(float3(.092,.126,.136)*lifting+corona);
        c=c*(1.-.72*light.y*lum*.756)+float3(.22,.285,.319)*light.x*lum;
    }
    return float4(c,cloth);
}
[numthreads(8,8,1)]
void Scene(uint3 id:SV_DispatchThreadID){
    if(any(id.xy>=uint2(res)))return;
    float2 uv=(float2(id.xy)+.5)/res;
    float2 m=chart(uv);
    float4 paint=0.;
    [branch] if(local<.5)paint=world(uv,m);
    [branch] if(phase<.66){
        float4 lineInk=cut(m.yx);
        float background=paint.a*(1.-lineInk.a);
        float alpha=background+lineInk.a;
        paint=float4((lineInk.rgb*lineInk.a+paint.rgb*background)/max(.0001,alpha),alpha);
    }
    [branch] if(turn>.377 && turn<.817){
        float4 reflection=strike(uv);
        float front=max(paint.a,reflection.a);
        paint.rgb=(paint.rgb*paint.a+reflection.rgb*reflection.a)/max(.0001,front);
        paint.a=front;
    }
    [branch] if(fade>0.){
        float2 a=uv-.5;
        a.y-=.20*a.x+.035;
        float wave=fbm(float2(a.x*4.39-clockTime*.45,a.y*10.+sin(a.x*6.)*.671))-.5;
        float edge=.69*abs(a.y)+.31*abs(a.x)+wave*.19;
        float distance=edge-lerp(-.245,.916,ramp(.0,1.,fade));
        float keep=ramp(-.156,.161,distance);
        float streak=band(distance-.002,.084)*ramp(.001,.22,fade);
        paint.rgb=paint.rgb*(1.-.36*streak)+float3(.064,.17,.274)*streak;
        paint.a*=keep*(1.-ramp(.744,.98,fade));
    }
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
    float vig=1.0-.48*dot(q,q);
    float3 rgb=tone(base.rgb*vig);
    // Bit-depth dither in the blue-black penumbra.
    float bayer=frac(52.982*frac(dot(float2(id.xy),float2(.06711056,.00583715))))-.5;
    rgb+=bayer/246.;
    uint4 px=(uint4)round(255.*saturate(float4(rgb*base.a,base.a)));
    outputFrame[id.xy]=px.b | (px.g<<8) | (px.r<<16) | (px.a<<24);
}
