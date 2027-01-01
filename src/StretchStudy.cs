// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using U=YiShi.StudioUI;

namespace YiShi {
    // The pane supplies a finite viewport even inside the parent ScrollViewer.
    // Only the transcript scrolls at normal window sizes. At very small heights
    // the outer page can still reach every control.
    internal sealed class StretchStudy:Grid {
        internal static StretchStudy Rows(StackPanel source,params UIElement[] flexible){
            var grid=new StretchStudy();
            while(source.Children.Count>0){
                var child=source.Children[0];source.Children.RemoveAt(0);
                bool stretch=Array.IndexOf(flexible,child)>=0;
                SetRow(child,grid.RowDefinitions.Count);
                grid.RowDefinitions.Add(new RowDefinition{Height=stretch?new GridLength(1,GridUnitType.Star):GridLength.Auto});
                grid.Children.Add(child);
            }
            return grid;
        }
        // The device panel and the call status row can grow independently.
        // Give both sides a readable minimum even when extra options are open.
        internal double CallMinimum(double availableWidth){
            double result=0;
            foreach(UIElement child in Children){
                var row=RowDefinitions[GetRow(child)];
                if(row.Height.IsStar){
                    row.MinHeight=120;
                    result+=row.MinHeight;
                }else{
                    child.Measure(new Size(Math.Max(320,availableWidth),Double.PositiveInfinity));
                    result+=Math.Ceiling(child.DesiredSize.Height);
                }
            }
            return result+2;
        }
        internal void Attach(ScrollViewer viewport,double minimum){
            MinHeight=minimum;
            SetBinding(HeightProperty,new Binding("ViewportHeight"){Source=viewport,Mode=BindingMode.OneWay});
        }
        // Keep gaps and utility icons fixed. Longer controls share spare width.
        internal static Grid Strip(UIElement[] items,params double[] widths){
            var grid=U.Row(items,widths);
            for(int i=0;i<items.Length;i++){
                if(items[i]==null||widths[i]<38)continue;
                var col=grid.ColumnDefinitions[i];
                col.MinWidth=Math.Floor(widths[i]*.84);
                col.Width=new GridLength(widths[i],GridUnitType.Star);
            }
            return grid;
        }
        internal static int InitialHeight(int standard,int work,double dpi){
            return Math.Max(standard,Math.Min(Win.Px(892*dpi),Win.Px(work*.90)));
        }
    }
}
