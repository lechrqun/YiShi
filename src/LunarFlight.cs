// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;

namespace YiShi {
    // The eye stays at the same point above the lake. The stroke, sky and
    // reflected sky all use this projection. Only a ginkgo leaf flies past.
    internal static class LunarFlight {
        static double G(double u,double a,double b){u=Win.Limit((u-a)/(b-a),0,1);return u*u*(3-2*u);}
        internal const double Strike=.425*MoonTide.Stage, Land=.864;
        internal static void Pose(ref LunarDevice.Uniforms f){
            double p=f.phase,t=f.seconds;
            double narrow=Win.Limit(f.aspect,0,1);
            double sea=.5+.137*narrow;
            double r=.243*narrow;
            double lift=G(p,.451,.698),settle=G(p,.684,1);
            f.horizon=(float)sea;
            f.radius=(float)r;
            f.cy=(float)(.5+lift*(sea-r-.5-narrow*(.049-.036*settle)));
            f.eyeHeight=1.17f;f.lens=1.1f;
            f.cutDepth=(float)(f.eyeHeight*f.lens/(.5+r-sea));

            // A three-dimensional glide with a stalled, rolling descent.
            // At contact preserve the same x,z position for the ripple.
            double v=Win.Limit((p-.325)/(Land-.325),0,1);
            double fall=.79*v+.21*G(v,.01,.987);
            double near=f.eyeHeight*f.lens/(.842-sea);
            double z=near+3.1*(1-v)+.23*Math.Sin(v*12.0)*(1-v);
            double sx=.716-.052*v+.054*Math.Sin(8.7*v-1.7)*(1-v);
            double sy=.318+(.842-.318)*fall+.033*Math.Sin(v*13.4)*(1-v);
            f.leafX=(float)((sx-.5)*Math.Min(f.aspect,2.12)*z/f.lens);
            f.leafY=(float)(Math.Max(.002,f.eyeHeight+(sea-sy)*z/f.lens));
            f.leafZ=(float)z;
            double roll=1-G(v,.916,1);
            f.leafSpin=(float)(v*8.97-.65+.42*Math.Sin(v*13.9)+.11*Math.Sin(t*2.2)*(1-roll));
            f.leafTilt=(float)(roll*(1.16+1.03*Math.Sin(v*14.2+.33))+.063+.029*Math.Sin(t*4.1));
            f.contact=p<Land?-1:(float)(2.85*(p-Land)+.31*Math.Max(0,t-4.1));
        }
    }
}
