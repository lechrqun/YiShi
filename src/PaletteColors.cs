// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class PaletteFace {
        static string Letter(string c){
            if(!U.Night || c==White || c=="F3F6FF")return c;
            switch(c){
                case Blue:case "3968A5":return U.Accent;
                case "BB3D33":return U.Warn;
                case "A25C26":case "985633":return "F7C58F";
                case "246856":return "A0DEC5";
                case "6452A3":return "CEBCFF";
                case Quiet:case Secondary:case "939CAA":case "84919E":case "687481":case "83909F":case "798494":return U.Soft;
                default:return U.Main;
            }
        }
        static string Surface(string c){
            if(!U.Night)return c;
            switch(c){
                case "F6F7F9":return U.Paper;
                case White:return U.Card;
                case "EDF0F4":case "EBEEF3":return "101826";
                case "F0F5FB":case "F0F5FC":case "F6F8FB":case "F7FAFD":case "EFF2F6":case "F2F5F9":
                case "F3F5F7":case "F0F3F8":case "F3F5F8":case "F1F4F8":case "EFF4FC":case "F3F6FB":
                case "E8EDF4":case "E8EDF5":case "F2F3F6":case "EDF7F1":case "FFF6ED":case "F4F1FE":return U.Quiet;
                case "E6EBF2":case "E7EBF1":case "E8ECF1":case "E4EAF2":case "DCE3EB":case "CED9E8":case "E1E7EF":return "3B4D66";
                case "E8F1FF":case "E0ECFF":case "E8F2FF":case "D8E6FC":case "E9F2FE":case "EAF2FF":
                case "ECF3FF":case "ECF4FF":case "D8E1EE":case "E4EDF9":return "294264";
                case "EBEDF0":case "DCE1E7":case "C7CDD6":case "D8DDE5":case "E2E6ED":case "E2E6EA":
                case "DFE3E9":case "DCE1E8":case "DAE0E8":case "D6DBE1":case Edge:return U.BorderInk;
                case "FAE6E4":return "5C3740";
                case "C8CFD7":case "ADB7C4":return "50627A";
                default:return c;
            }
        }
    }
}
