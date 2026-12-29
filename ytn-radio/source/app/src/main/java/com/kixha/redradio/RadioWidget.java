package com.kixha.redradio;

import android.app.*;
import android.appwidget.*;
import android.content.*;
import android.net.Uri;
import android.os.*;
import android.view.View;
import android.text.SpannableString;
import android.text.Spanned;
import android.text.style.RelativeSizeSpan;
import android.widget.RemoteViews;
import android.widget.Toast;
import androidx.media3.common.Player;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.session.MediaController;
import androidx.media3.session.SessionToken;
import com.google.common.util.concurrent.ListenableFuture;
import java.util.Locale;
import org.json.JSONArray;

@UnstableApi
public final class RadioWidget extends AppWidgetProvider {
    private static final String CLICK="com.kixha.redradio.WIDGET";
    private static final int[] KEYS={R.id.fav0,R.id.fav1,R.id.fav2,R.id.fav3};
    private static final int FLAGS=PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE;
    static void pin(Activity activity){
        AppWidgetManager manager=AppWidgetManager.getInstance(activity);
        try{
            if(manager.isRequestPinAppWidgetSupported()&&
                manager.requestPinAppWidget(new ComponentName(activity,RadioWidget.class),null,null))return;
        }catch(RuntimeException ignored){}
        Toast.makeText(activity,"홈 화면을 길게 눌러 위젯에서 Kixha’s Radio를 추가하세요",Toast.LENGTH_LONG).show();
    }
    private static PendingIntent action(Context c,int a,int f){
        Intent i=new Intent(c,RadioWidget.class).setAction(CLICK)
            .setData(Uri.parse("kixharadio://widget/"+a+"/"+f)).putExtra("area",a).putExtra("frequency",f);
        return PendingIntent.getBroadcast(c,0,i,FLAGS);
    }
    @Override public void onReceive(Context c,Intent intent){
        if(Intent.ACTION_MY_PACKAGE_REPLACED.equals(intent.getAction())){update(c);return;}
        if(!CLICK.equals(intent.getAction())){super.onReceive(c,intent);return;}
        Context app=c.getApplicationContext();
        int a=intent.getIntExtra("area",-2),f=intent.getIntExtra("frequency",0);
        PendingResult pending=goAsync();
        Handler main=new Handler(Looper.getMainLooper());
        ListenableFuture<MediaController> future=new MediaController.Builder(app,
            new SessionToken(app,new ComponentName(app,RadioService.class))).buildAsync();
        Runnable timeout=()->future.cancel(true);
        main.postDelayed(timeout,5500);
        future.addListener(()->{
            main.removeCallbacks(timeout);
            try{
                future.get();
                RadioService service=RadioService.active;
                if(service==null)throw new IllegalStateException();
                if(a==-1)service.toggle();
                else if(service.favorites.contains(a,f)&&(!service.fm||f>0)){
                    service.select(a,f,-1,true);
                }
                update(app);
            }catch(Exception e){
                Toast.makeText(app,"라디오 앱을 열어 다시 시도하세요",Toast.LENGTH_SHORT).show();
            }finally{
                main.postDelayed(()->{
                    MediaController.releaseFuture(future);
                    pending.finish();
                },1200);
            }
        },main::post);
    }
    @Override public void onUpdate(Context c,AppWidgetManager manager,int[] ids){update(c);}
    @Override public void onAppWidgetOptionsChanged(Context c,AppWidgetManager manager,int id,Bundle options){update(c);}
    private static String number(int f){return f<0?Integer.toString(-f):String.format(Locale.ROOT,"%.1f",f/10.0);}
    static void update(Context c){
        AppWidgetManager manager=AppWidgetManager.getInstance(c);
        if(manager==null)return;
        int[] ids=manager.getAppWidgetIds(new ComponentName(c,RadioWidget.class));
        if(ids.length==0)return;
        RadioService s=RadioService.active;
        SharedPreferences prefs=c.getSharedPreferences("radio2",Context.MODE_PRIVATE);
        Stations book=s==null?new Stations(c):s.book;
        int area=s==null?prefs.getInt("area",0):s.area;
        int f=s==null?prefs.getInt("frequency",945):s.frequency;
        int ch=book.at(area,f);
        boolean fm=s==null?prefs.getBoolean("fm",false):s.fm;
        Player player=s==null?null:s.player();
        boolean wants=player!=null&&player.getPlayWhenReady();
        boolean playable=fm||book.has(ch);
        String status=!playable?(ch<0?"빈 주파수":"미제공"):
            s!=null&&(fm?!s.tuner.error.isEmpty():!s.failed.isEmpty())?"연결 실패":
            player!=null&&player.isPlaying()?(fm?"내장 FM":"LIVE"):wants?"연결 중":fm?"내장 FM":"정지";
        String name=ch<0?(fm?"FM 수신기":"빈 주파수"):book.names.optString(ch);
        String detail=book.regions.optString(area)+" · "+(f<0?"AM ":"FM ")+number(f)+" · "+status;
        RemoteViews v=new RemoteViews(c.getPackageName(),R.layout.radio_widget);
        PendingIntent open=PendingIntent.getActivity(c,0,new Intent(c,MainActivity.class)
                .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP),FLAGS);
        v.setOnClickPendingIntent(R.id.base,open);
        v.setOnClickPendingIntent(R.id.open,open);
        v.setTextViewText(R.id.station,name);
        v.setTextViewText(R.id.detail,detail);
        v.setImageViewResource(R.id.transport,wants?R.drawable.ruby_pause:R.drawable.ruby_play);
        v.setContentDescription(R.id.transport,playable?(wants?"일시정지":"재생"):"방송국 선택");
        v.setOnClickPendingIntent(R.id.transport,playable?action(c,-1,0):open);
        v.setInt(R.id.transport,"setImageAlpha",playable?255:95);
        JSONArray fav=(s==null?new Favorites(c,book):s.favorites).rows(fm);
        v.setViewVisibility(R.id.presets,fav.length()==0?View.GONE:View.VISIBLE);
        for(int k=0;k<KEYS.length;k++){
            int id=KEYS[k];JSONArray row=fav.optJSONArray(k);
            v.setViewVisibility(id,row==null?View.GONE:View.VISIBLE);
            if(row==null)continue;
            int a=row.optInt(0),freq=row.optInt(1),i=row.optInt(2);
            boolean selected=a==area&&f==freq;
            boolean duplicate=false;
            for(int h=0;h<Math.min(4,fav.length());h++){
                if(k!=h&&fav.optJSONArray(h).optInt(1)==freq){duplicate=true;break;}
            }
            String title=book.names.optString(i,"FM").replace("YTN 라디오","YTN").replace("KBS 클래식FM","KBS 클래식");
            String caption=duplicate?book.regions.optString(a):title.replace("KBS 1라디오","KBS 1R").replace("KBS 3라디오","KBS 3R");
            String digits=(freq<0?"AM ":"")+number(freq);
            SpannableString text=new SpannableString(digits+"\n"+caption);
            text.setSpan(new RelativeSizeSpan(.76f),digits.length()+1,text.length(),Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            v.setTextViewText(id,text);
            v.setContentDescription(id,book.regions.optString(a)+" "+book.names.optString(i,"FM")+" "+Stations.dial(freq));
            v.setTextColor(id,selected?0xff641020:0xffffffff);
            v.setInt(id,"setBackgroundResource",selected?R.drawable.ruby_active:R.drawable.ruby_key);
            v.setOnClickPendingIntent(id,action(c,a,freq));
        }
        manager.updateAppWidget(ids,v);
    }
}
