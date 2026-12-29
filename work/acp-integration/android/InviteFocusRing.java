package com.xuanjun.mobile;

import android.graphics.Color;
import android.graphics.Rect;
import android.graphics.drawable.GradientDrawable;
import android.view.View;
import android.view.ViewGroup;
import android.widget.EditText;

/** Draw the invitation field outline on its padded container, outside the hit area. */
public final class InviteFocusRing {
    private InviteFocusRing() {}

    public static void bind(ViewGroup container, EditText field, int color, int stroke, int gap, int radius) {
        GradientDrawable ring=new GradientDrawable();
        ring.setColor(Color.TRANSPARENT);
        ring.setStroke(stroke,color);
        ring.setCornerRadius(radius+gap+stroke);
        Runnable refresh=()->{
            container.getOverlay().remove(ring);
            if(!field.isAttachedToWindow()||!field.isFocused()||field.getWidth()==0)return;
            Rect bounds=new Rect(0,0,field.getWidth(),field.getHeight());
            container.offsetDescendantRectToMyCoords(field,bounds);
            bounds.inset(-gap-stroke,-gap-stroke);
            ring.setBounds(bounds);
            container.getOverlay().add(ring);
        };
        field.setOnFocusChangeListener((v,focused)->refresh.run());
        field.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
            final android.view.ViewTreeObserver.OnGlobalLayoutListener layout=()->{
                if(field.isFocused())refresh.run();
            };
            public void onViewAttachedToWindow(View v){
                v.getViewTreeObserver().addOnGlobalLayoutListener(layout);
                refresh.run();
            }
            public void onViewDetachedFromWindow(View v){
                v.getViewTreeObserver().removeOnGlobalLayoutListener(layout);
                container.getOverlay().remove(ring);
            }
        });
    }
}
