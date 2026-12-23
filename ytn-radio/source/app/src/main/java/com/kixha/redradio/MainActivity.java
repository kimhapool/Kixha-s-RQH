package com.kixha.redradio;

import android.annotation.SuppressLint;
import android.app.Activity;
import android.content.*;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.FrameLayout;
import androidx.media3.common.Player;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.session.*;
import com.google.common.util.concurrent.ListenableFuture;
import org.json.JSONObject;

@UnstableApi
public final class MainActivity extends Activity {
    private WebView view;
    private ListenableFuture<MediaController> future;
    private MediaController controller;
    private boolean loaded, visible;
    private String last="";
    private final Handler ui=new Handler(Looper.getMainLooper());
    private final Runnable clock = new Runnable(){
        @Override public void run(){
            refresh();
            if(visible) ui.postDelayed(this,750);
        }
    };

    @SuppressLint("SetJavaScriptEnabled")
    @Override protected void onCreate(Bundle state){
        super.onCreate(state);
        FrameLayout host=new FrameLayout(this);
        host.setOnApplyWindowInsetsListener((v,insets)->{
            v.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),
                    insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets;
        });
        view=new WebView(this);
        host.addView(view,new FrameLayout.LayoutParams(-1,-1));
        view.setBackgroundColor(0xff20090f);
        view.setVerticalScrollBarEnabled(false);
        view.setOverScrollMode(View.OVER_SCROLL_NEVER);
        WebSettings options=view.getSettings();
        options.setAllowContentAccess(false);
        options.setAllowFileAccess(false);
        options.setBlockNetworkLoads(true);
        options.setJavaScriptEnabled(true);
        options.setTextZoom(100);
        view.setWebViewClient(new WebViewClient(){
            @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r){return true;}
            @Override public void onPageFinished(WebView v,String url){loaded=true;last="";refresh();}
        });
        view.addJavascriptInterface(new Actions(),"Radio");
        setContentView(host);
        view.loadUrl("file:///android_asset/index.html");
        if(Build.VERSION.SDK_INT>=33) getOnBackInvokedDispatcher().registerOnBackInvokedCallback(
                android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT,this::goBack);
    }

    private void goBack(){
        view.evaluateJavascript("window.closePanel && closePanel()", result->{
            if(!"true".equals(result))moveTaskToBack(true);
        });
    }
    @Override public void onBackPressed(){goBack();}

    @Override protected void onStart(){
        super.onStart(); visible=true; view.onResume(); last="";
        ListenableFuture<MediaController> pending=new MediaController.Builder(this,
                new SessionToken(this,new ComponentName(this,RadioService.class))).buildAsync();
        future=pending;
        pending.addListener(()->{
            if(future!=pending)return;
            try{
                controller=pending.get();
                controller.addListener(new Player.Listener(){
                    @Override public void onEvents(Player p, Player.Events events){refresh();}
                });
                refresh();
            }catch(Exception e){
                view.evaluateJavascript("document.querySelector('.sub').textContent='앱을 다시 열어 주세요'",null);
            }
        },ui::post);
        clock.run();
    }
    private void refresh(){
        RadioService s=RadioService.active;
        if(!loaded||!visible||s==null||controller==null)return;
        try {
            int state=controller.getPlaybackState();
            boolean wants=controller.getPlayWhenReady();
            String status=!s.failed.isEmpty()?s.failed:s.retrying?"재연결 중":wants && state==Player.STATE_BUFFERING?"연결 중":wants&&!controller.isPlaying()?"대기 중":"";
            JSONObject data=new JSONObject().put("playing",controller.isPlaying()).put("wants",wants)
                    .put("status",status).put("volume",Math.round(100*controller.getVolume()))
                    .put("timer",s.timerChoice).put("left",Math.max(0,(s.timerEnd-SystemClock.elapsedRealtime()+59999)/60000))
                    .put("items",s.guide.entries).put("index",s.guide.position);
            String value=data.toString();
            if(!last.equals(value)){
                last=value;
                view.evaluateJavascript("window.render && render("+value+")",null);
            }
        }catch(Exception e){android.util.Log.w("RedRadio","UI update",e);}
    }
    private final class Actions {
        @JavascriptInterface public void send(String action,int value){
            ui.post(()->{
                RadioService s=RadioService.active;
                if(controller==null||s==null||!visible)return;
                switch(action){
                    case "play":
                        if(controller.getPlayWhenReady())controller.pause();
                        else {
                            if(controller.getPlaybackState()==Player.STATE_IDLE)controller.prepare();
                            controller.play();
                        }
                        break;
                    case "volume":
                        controller.setVolume(Math.min(100,Math.max(0,value))/100f);
                        break;
                    case "timer":
                        if(value>=0 && value<=180)s.timer(value);
                        break;
                    case "refresh":s.guide.fetch();break;
                }
                refresh();
            });
        }
    }
    @Override protected void onStop(){
        visible=false;ui.removeCallbacks(clock);
        if(future!=null)MediaController.releaseFuture(future);
        future=null;controller=null;
        view.onPause();super.onStop();
    }
    @Override protected void onDestroy(){
        view.removeJavascriptInterface("Radio");
        ((ViewGroup)view.getParent()).removeView(view);
        view.destroy();super.onDestroy();
    }
}
