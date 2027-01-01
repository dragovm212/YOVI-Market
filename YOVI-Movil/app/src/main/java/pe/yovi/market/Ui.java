package pe.yovi.market;

import android.app.Activity;
import android.os.Bundle;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.view.*;
import android.widget.*;
import android.text.TextUtils;
import android.util.TypedValue;

abstract class Ui extends Activity {
    static final int INK=0xff132f3b, SUB=0xff526a75, GREEN=0xff007553, MINT=0xffe2f5ec,
        PAPER=0xffffffff, BG=0xfff2f6f7, LINE=0xffdae5e8, WARN=0xff92411d;
    static final int FULL=-1, AUTO=-2;
    LinearLayout root,body;
    ScrollView scroll;
    TextView notice;
    ProgressBar progress;

    @Override protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        root=new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(BG);
        root.setOnApplyWindowInsetsListener((view,insets)->{
            if(android.os.Build.VERSION.SDK_INT>=30) {
                android.graphics.Insets bars=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout()|WindowInsets.Type.ime());
                view.setPadding(bars.left,bars.top,bars.right,bars.bottom);
            }
            return insets;
        });
        if(android.os.Build.VERSION.SDK_INT>=30)getWindow().setDecorFitsSystemWindows(false);
        setContentView(root);
    }
    int dp(int n){return (int)(n*getResources().getDisplayMetrics().density+0.5f);}
    void pad(View v,int h,int t){v.setPadding(dp(h),dp(t),dp(h),dp(t));}
    void space(LinearLayout container,int height){
        container.addView(new Space(this),new LinearLayout.LayoutParams(FULL,dp(height)));
    }
    void divider(LinearLayout c){
        View v=new View(this);v.setBackgroundColor(LINE);
        c.addView(v,new LinearLayout.LayoutParams(FULL,dp(1)));
    }
    void shape(View v,int fill,int border,int radius){
        GradientDrawable bg=new GradientDrawable();
        bg.setColor(fill);bg.setCornerRadius(dp(radius));
        if(border!=0)bg.setStroke(dp(1),border);
        v.setBackground(bg);
    }
    LinearLayout box(LinearLayout parent,boolean row){
        LinearLayout b=new LinearLayout(this);
        b.setOrientation(row?LinearLayout.HORIZONTAL:LinearLayout.VERTICAL);
        if(row)b.setGravity(Gravity.CENTER_VERTICAL);
        if(parent!=null)parent.addView(b,new LinearLayout.LayoutParams(FULL,AUTO));
        return b;
    }
    void flex(View v,int left){
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,AUTO,1);
        lp.leftMargin=dp(left);
        v.setLayoutParams(lp);
    }
    TextView text(LinearLayout p,String label,int size,int colour,boolean bold){
        TextView v=new TextView(this);
        v.setText(label);v.setTextSize(size);v.setTextColor(colour);
        if(bold)v.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));
        v.setLineSpacing(dp(2),1);
        p.addView(v,new LinearLayout.LayoutParams(p.getOrientation()==LinearLayout.HORIZONTAL?AUTO:FULL,AUTO));
        return v;
    }
    void fit(TextView v,int max){
        v.setMaxLines(1);
        v.setAutoSizeTextTypeUniformWithConfiguration(12,max,1,TypedValue.COMPLEX_UNIT_SP);
        v.setEllipsize(TextUtils.TruncateAt.END);
    }
    Button button(LinearLayout p,String title,boolean primary,Runnable click){
        Button b=new Button(this);
        b.setAllCaps(false);b.setText(title);b.setTextSize(15);b.setTextColor(primary?PAPER:GREEN);
        b.setMinWidth(0);b.setMinimumWidth(0);b.setMinHeight(dp(48));b.setMinimumHeight(dp(48));
        b.setElevation(0);b.setStateListAnimator(null);
        shape(b,primary?GREEN:MINT,0,13);pad(b,12,8);
        b.setOnClickListener(v->click.run());
        p.addView(b,new LinearLayout.LayoutParams(p.getOrientation()==LinearLayout.HORIZONTAL?AUTO:FULL,AUTO));
        return b;
    }
    EditText input(LinearLayout p,String title,String hint,int type){
        space(p,14);text(p,title,14,INK,true);space(p,5);
        EditText e=new EditText(this);
        e.setSingleLine();e.setInputType(type);e.setTextSize(16);e.setTextColor(INK);
        e.setHint(hint);e.setHintTextColor(SUB);e.setSaveEnabled(false);
        e.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        shape(e,PAPER,LINE,12);pad(e,12,13);
        p.addView(e,new LinearLayout.LayoutParams(FULL,AUTO));
        return e;
    }
    LinearLayout card(LinearLayout p){
        LinearLayout c=box(p,false);shape(c,PAPER,LINE,18);pad(c,17,16);
        return c;
    }
    void begin(boolean signedIn,Runnable lock){
        root.removeAllViews();
        LinearLayout top=box(root,true);pad(top,17,10);top.setBackgroundColor(PAPER);
        ImageView logo=new ImageView(this);logo.setImageResource(R.drawable.yovi_logo);
        logo.setScaleType(ImageView.ScaleType.FIT_CENTER);
        top.addView(logo,new LinearLayout.LayoutParams(dp(54),dp(46)));
        LinearLayout name=box(top,false);flex(name,10);
        text(name,"YOVI Market",18,INK,true);
        text(name,"Panel del dueño",13,SUB,false);
        if(signedIn)button(top,"Bloquear",false,lock);
        progress=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);
        progress.setIndeterminate(true);progress.setVisibility(View.INVISIBLE);
        root.addView(progress,new LinearLayout.LayoutParams(FULL,dp(3)));
        notice=text(root,"",14,WARN,true);
        notice.setBackgroundColor(0xffffedda);
        notice.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        pad(notice,16,10);notice.setVisibility(View.GONE);
        scroll=new ScrollView(this);scroll.setFillViewport(true);
        root.addView(scroll,new LinearLayout.LayoutParams(FULL,0,1));
        body=box(null,false);
        int edge=Math.max(16,(getResources().getConfiguration().screenWidthDp-620)/2);
        pad(body,edge,18);
        scroll.addView(body,new ScrollView.LayoutParams(FULL,AUTO));
    }
    void note(String text){
        notice.setText(text);
        notice.setVisibility(text.isEmpty()?View.GONE:View.VISIBLE);
    }
    void block(LinearLayout p,String title){
        space(p,20);text(p,title,19,INK,true);space(p,10);
    }
    void line(LinearLayout parent,String label,String amount,boolean strong){
        LinearLayout row=box(parent,true);pad(row,0,6);
        flex(text(row,label,15,strong?INK:SUB,strong),0);
        TextView number=text(row,amount,15,strong?GREEN:INK,true);
        number.setMaxWidth(dp(155));number.setGravity(Gravity.END);
        number.setPadding(dp(6),0,0,0);
    }
}
