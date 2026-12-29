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
    private boolean loaded, visible, initialized;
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
            @Override public void onPageFinished(WebView v,String url){loaded=true;initialized=false;last="";refresh();}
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
            if(!initialized){view.evaluateJavascript("window.setup("+s.book.screen+")",null);initialized=true;}
            Player p=s.player();
            boolean wants=p.getPlayWhenReady(),ytn=!s.fm&&s.channel==s.book.ytn;
            String status=s.fm?(!s.tuner.error.isEmpty()?s.tuner.error:wants&&s.tuner.readback==0?"주파수 맞추는 중":s.tuner.readback!=0?"수신기 주파수 확인됨":""):
                    !s.failed.isEmpty()?s.failed:s.retrying?"재연결 중":wants&&p.getPlaybackState()==Player.STATE_BUFFERING?"연결 중":wants&&!p.isPlaying()?"대기 중":"";
            JSONObject data=new JSONObject().put("playing",p.isPlaying()).put("wants",wants)
                    .put("status",status).put("volume",Math.round(100*s.web.getVolume()))
                    .put("favorites",s.favorites.rows(s.fm)).put("fm",s.fm).put("frequency",s.frequency).put("channel",s.channel).put("area",s.area)
                    .put("timer",s.timerChoice).put("left",Math.max(0,(s.timerEnd-SystemClock.elapsedRealtime()+59999)/60000))
                    .put("items",ytn?s.guide.entries:new org.json.JSONArray()).put("index",ytn?s.guide.position:-1);
            String value=data.toString();
            if(!last.equals(value)){
                last=value;
                view.evaluateJavascript("window.render && render("+value+")",null);
            }
        }catch(Exception e){android.util.Log.w("RedRadio","UI update",e);}
    }
    private final class Actions {
        @JavascriptInterface public void tune(int area,int frequency,int channel,boolean start){
            ui.post(()->{
                RadioService s=RadioService.active;
                if(controller==null||s==null||!visible)return;
                s.select(area,frequency,channel,start);
                last="";refresh();
            });
        }
        @JavascriptInterface public void swap(int fromArea,int fromFrequency,int area,int frequency){
            ui.post(()->{
                RadioService s=RadioService.active;
                if(!visible||s==null||controller==null)return;
                if(!s.favorites.swap(fromArea,fromFrequency,area,frequency,s.fm))return;
                int i=s.book.at(area,frequency);
                if(s.area!=area||s.frequency!=frequency||!s.player().getPlayWhenReady())
                    s.select(area,frequency,i,s.fm||s.book.has(i));
                s.widgetChanged();
                refresh();
            });
        }
        @JavascriptInterface public void favorite(int area,int frequency,int operation){
            ui.post(()->{
                RadioService s=RadioService.active;
                if(!visible||s==null||controller==null)return;
                s.favorites.change(area,frequency,operation,s.fm);
                s.widgetChanged();
                refresh();
            });
        }
        @JavascriptInterface public void send(String action,int value){
            ui.post(()->{
                RadioService s=RadioService.active;
                if(controller==null||s==null||!visible)return;
                switch(action){
                    case "haptic":view.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS);break;
                    case "pin":RadioWidget.pin(MainActivity.this);break;
                    case "play":s.toggle();break;
                    case "mode":s.switchMode(value==1);break;
                    case "samsung":
                        if(!s.fm)return;
                        try{
                            Intent intent=getPackageManager().getLaunchIntentForPackage("com.sec.android.app.fm");
                            if(intent==null)throw new ActivityNotFoundException();
                            s.tuner.request(false);startActivity(intent);
                        }catch(Exception e){s.tuner.error="삼성 라디오 앱을 열 수 없습니다";}
                        break;
                    case "volume":
                        s.web.setVolume(Math.min(100,Math.max(0,value))/100f);
                        break;
                    case "timer":
                        if(value>=0 && value<=180)s.timer(value);
                        break;
                    case "refresh":if(!s.fm&&s.channel==s.book.ytn)s.guide.fetch();break;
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
