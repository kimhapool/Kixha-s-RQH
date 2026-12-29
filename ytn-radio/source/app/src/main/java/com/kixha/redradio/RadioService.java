package com.kixha.redradio;

import android.app.PendingIntent;
import android.content.*;
import android.os.*;
import androidx.media3.common.*;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.datasource.*;
import androidx.media3.exoplayer.ExoPlayer;
import androidx.media3.exoplayer.source.DefaultMediaSourceFactory;
import androidx.media3.session.*;
import androidx.media3.session.MediaSession.ControllerInfo;
import com.google.common.collect.ImmutableList;
import com.google.common.util.concurrent.*;
import java.util.*;
import org.json.JSONArray;

@UnstableApi
public final class RadioService extends MediaLibraryService {
    static RadioService active;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private MediaLibrarySession session;
    ExoPlayer web;
    SamsungTuner tuner;
    Stations book;
    Favorites favorites;
    private final Runnable repaint=()->RadioWidget.update(this);
    void widgetChanged(){
        if(active!=this)return;
        handler.removeCallbacks(repaint);
        handler.postDelayed(repaint,80);
    }
    Guide guide;
    private SharedPreferences prefs;
    private byte[] cover;
    int area,frequency,channel,timerChoice;
    long timerEnd;
    boolean fm;
    int retries;
    boolean retrying;
    String failed="";
    Player player(){return fm?tuner:web;}
    private final Runnable retry=()->{
        retrying=false;
        if(!fm&&web.getPlayWhenReady()&&book.has(channel)){
            web.seekToDefaultPosition();web.prepare();web.play();
        }
    };
    private final Runnable tick=new Runnable(){
        public void run(){
            if(!fm&&channel==book.ytn)guide.update();
            if(timerEnd>0&&SystemClock.elapsedRealtime()>=timerEnd){timer(0);player().pause();}
            handler.postDelayed(this,1000);
        }
    };
    void timer(int minutes){
        timerChoice=minutes;
        timerEnd=minutes>0?SystemClock.elapsedRealtime()+minutes*60000L:0;
    }
    MediaItem item(int a,int f,int i,boolean art){
        String dial=Stations.dial(f);
        String name=i<0?dial:book.names.optString(i);
        boolean y=i==book.ytn && !fm && guide!=null;
        MediaMetadata.Builder meta=new MediaMetadata.Builder().setTitle(y&&art?guide.now:name)
                .setArtist((y?name:book.regions.optString(a))+" · "+dial)
                .setSubtitle(dial).setStation(name).setIsBrowsable(false).setIsPlayable(true)
                .setMediaType(MediaMetadata.MEDIA_TYPE_RADIO_STATION);
        if(art && cover!=null)meta.setArtworkData(cover,MediaMetadata.PICTURE_TYPE_FRONT_COVER);
        MediaItem.Builder b=new MediaItem.Builder().setMediaId(Stations.id(a,f,i)).setMediaMetadata(meta.build());
        if(!fm&&book.has(i)){
            b.setUri(book.uri(i));
            if(book.hls(i))b.setMimeType(MimeTypes.APPLICATION_M3U8);
        }
        return b.build();
    }
    private void save(){
        prefs.edit().putInt("area",area).putInt("frequency",frequency).putInt("channel",channel).putBoolean("fm",fm).apply();
        widgetChanged();
    }
    private void clearRetry(){
        handler.removeCallbacks(retry);retrying=false;retries=0;failed="";
    }
    void switchMode(boolean radio){
        if(fm==radio)return;
        if(fm)tuner.request(false);
        else {web.pause();web.stop();web.clearMediaItems();}
        clearRetry();fm=radio;
        if(fm&&frequency<0){frequency=945;channel=book.at(area,frequency);}
        if(fm){tuner.error="";tuner.changed();}
        else setInternet();
        session.setPlayer(player());
        save();
        refreshLibrary();
    }
    void select(int a,int f,int i,boolean play){
        if(a<0||a>=book.regions.length()||!book.valid(f)||(fm&&f<0))return;
        if(i<0)i=book.at(a,f);
        if(i>=0&&!book.matches(a,f,i))return;
        boolean different=a!=area;
        area=a;frequency=f;channel=i;clearRetry();save();
        if(fm)tuner.request(play);
        else{
            web.pause();web.stop();setInternet();
            if(play&&book.has(i)){web.prepare();web.play();}
        }
        if(different)refreshLibrary();
    }
    void toggle(){
        if(fm){tuner.request(!tuner.getPlayWhenReady());return;}
        if(web.getPlayWhenReady()){web.pause();return;}
        if(!book.has(channel))return;
        clearRetry();
        if(web.getPlaybackState()==Player.STATE_IDLE)web.prepare();
        web.play();
    }
    private void setInternet(){
        if(book.has(channel))web.setMediaItem(item(area,frequency,channel,true));
        else web.clearMediaItems();
    }
    private void refreshLibrary(){
        if(session!=null){
            session.notifyChildrenChanged("root",channel>=0&&(fm||book.has(channel))?3:2,null);
            session.notifyChildrenChanged("local",book.channels.optJSONArray(area).length(),null);
        }
    }
    @Override public void onCreate(){
        super.onCreate();
        book=new Stations(this);
        favorites=new Favorites(this,book);
        prefs=getSharedPreferences("radio2",MODE_PRIVATE);
        area=prefs.getInt("area",0);
        if(area<0||area>=book.regions.length())area=0;
        fm=prefs.getBoolean("fm",false);
        frequency=prefs.getInt("frequency",945);
        if(!book.valid(frequency)||fm&&frequency<0)frequency=945;
        channel=prefs.getInt("channel",-1);
        if(!book.matches(area,frequency,channel))channel=book.at(area,frequency);
        DefaultMediaNotificationProvider notes=new DefaultMediaNotificationProvider.Builder(this).build();
        notes.setSmallIcon(R.drawable.signal);setMediaNotificationProvider(notes);
        try(var in=getAssets().open("cover.jpg")){
            cover=new byte[in.available()];new java.io.DataInputStream(in).readFully(cover);
        }catch(Exception ignored){}
        DefaultHttpDataSource.Factory net=new DefaultHttpDataSource.Factory().setUserAgent("KixhaRadio/2.0 Android")
                .setConnectTimeoutMs(8000).setReadTimeoutMs(12000);
        web=new ExoPlayer.Builder(this).setMediaSourceFactory(new DefaultMediaSourceFactory(
                new ResolvingDataSource.Factory(net,book::resolve)))
            .setAudioAttributes(new AudioAttributes.Builder().setUsage(C.USAGE_MEDIA).setContentType(C.AUDIO_CONTENT_TYPE_MUSIC).build(),true)
            .setHandleAudioBecomingNoisy(true).setWakeMode(C.WAKE_MODE_NETWORK).build();
        guide=new Guide(this,()->{
            if(!fm&&channel==book.ytn&&web.getMediaItemCount()==1&&!guide.now.contentEquals(String.valueOf(web.getMediaItemAt(0).mediaMetadata.title)))
                web.replaceMediaItem(0,item(area,frequency,channel,true));
        });
        tuner=new SamsungTuner(this);
        if(!fm)setInternet();
        web.addListener(new Player.Listener(){
            @Override public void onMediaItemTransition(MediaItem m,int reason){
                if(m==null||fm)return;
                int[] p=book.parse(m.mediaId);
                if(p==null)return;
                if(p[0]!=area||p[1]!=frequency||p[2]!=channel){
                    area=p[0];frequency=p[1];channel=p[2];clearRetry();save();refreshLibrary();
                }
            }
            @Override public void onIsPlayingChanged(boolean yes){if(yes)clearRetry();}
            @Override public void onPlayWhenReadyChanged(boolean ready,int reason){
                if(!ready){handler.removeCallbacks(retry);retrying=false;retries=0;}
                else if(!fm&&book.has(channel)){
                    failed="";
                    if(web.getPlaybackState()==Player.STATE_IDLE)web.prepare();
                    else if(web.isCurrentMediaItemLive())web.seekToDefaultPosition();
                }
            }
            @Override public void onPlaybackStateChanged(int state){if(state==Player.STATE_ENDED&&web.getPlayWhenReady())reconnect();}
            @Override public void onPlayerError(PlaybackException e){
                android.util.Log.w("Radio","channel="+channel+" "+e.getErrorCodeName());
                if(!fm&&web.getPlayWhenReady())reconnect();
            }
        });
        session=new MediaLibrarySession.Builder(this,player(),new Library())
            .setSessionActivity(PendingIntent.getActivity(this,0,new Intent(this,MainActivity.class),
                PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT)).build();
        Player.Listener widgetListener=new Player.Listener(){
            @Override public void onEvents(Player player,Player.Events events){
                if(events.containsAny(Player.EVENT_IS_PLAYING_CHANGED,Player.EVENT_PLAYBACK_STATE_CHANGED,
                    Player.EVENT_PLAY_WHEN_READY_CHANGED,Player.EVENT_PLAYER_ERROR,Player.EVENT_MEDIA_ITEM_TRANSITION))
                    widgetChanged();
            }
        };
        web.addListener(widgetListener);tuner.addListener(widgetListener);
        active=this;tick.run();widgetChanged();
    }
    void reconnect(){
        handler.removeCallbacks(retry);
        if(++retries>3){failed="연결 실패 · 재생을 눌러 재시도";retrying=false;web.pause();return;}
        retrying=true;handler.postDelayed(retry,1000L<<retries);
    }
    @Override public MediaLibrarySession onGetSession(ControllerInfo info){return session;}
    private MediaItem folder(String id,String name){
        return new MediaItem.Builder().setMediaId(id).setMediaMetadata(new MediaMetadata.Builder()
            .setTitle(name).setIsBrowsable(true).setIsPlayable(false).setMediaType(MediaMetadata.MEDIA_TYPE_FOLDER_RADIO_STATIONS).build()).build();
    }
    private final class Library implements MediaLibrarySession.Callback {
        private boolean playable(int f,int ch){return fm?f>0:book.has(ch);}
        @Override public ListenableFuture<LibraryResult<MediaItem>> onGetLibraryRoot(
                MediaLibrarySession s,ControllerInfo c,LibraryParams p){
            return Futures.immediateFuture(LibraryResult.ofItem(folder("root","Kixha's Radio"),p));
        }
        @Override public ListenableFuture<LibraryResult<ImmutableList<MediaItem>>> onGetChildren(
                MediaLibrarySession s,ControllerInfo c,String parent,int page,int size,LibraryParams p){
            List<MediaItem> list=new ArrayList<>();
            if(parent.equals("root")){
                if(channel>=0&&playable(frequency,channel))list.add(item(area,frequency,channel,false));
                list.add(folder("local","현재 지역 · "+book.regions.optString(area)));
                list.add(folder("regions","전국 지역"));
            }else if(parent.equals("regions")){
                for(int a=0;a<book.regions.length();a++)list.add(folder("r"+a,book.regions.optString(a)));
            }else{
                int a=parent.equals("local")?area:parent.matches("r[0-9]{1,3}")?Integer.parseInt(parent.substring(1)):-1;
                JSONArray group=book.channels.optJSONArray(a);
                if(group!=null)for(int k=0;k<group.length();k++){
                    JSONArray r=group.optJSONArray(k);int f=r.optInt(0),i=r.optInt(1);
                    if(playable(f,i))list.add(item(a,f,i,false));
                }
            }
            int lo=(int)Math.min(list.size(),Math.max(0,(long)page*size));
            int hi=(int)Math.min(list.size(),lo+Math.max(0L,(long)size));
            return Futures.immediateFuture(LibraryResult.ofItemList(list.subList(lo,hi),p));
        }
        @Override public ListenableFuture<LibraryResult<MediaItem>> onGetItem(
                MediaLibrarySession s,ControllerInfo c,String id){
            int[] p=book.parse(id);
            if(p!=null)return Futures.immediateFuture(LibraryResult.ofItem(item(p[0],p[1],p[2],true),null));
            if(id.equals("root")||id.equals("regions")||id.equals("local")||id.matches("r[0-9]{1,3}"))
                return Futures.immediateFuture(LibraryResult.ofItem(folder(id,id.startsWith("r")&&id.matches("r[0-9]+")?book.regions.optString(Integer.parseInt(id.substring(1))):"Kixha's Radio"),null));
            return Futures.immediateFuture(LibraryResult.ofError(-3));
        }
        @Override public ListenableFuture<List<MediaItem>> onAddMediaItems(MediaSession s,ControllerInfo c,List<MediaItem> items){
            for(MediaItem m:items){
                int[] p=book.parse(m.mediaId);
                if(p!=null&&playable(p[1],p[2]))return Futures.immediateFuture(ImmutableList.of(item(p[0],p[1],p[2],true)));
            }
            return Futures.immediateFuture(ImmutableList.of());
        }
        @Override public ListenableFuture<MediaSession.MediaItemsWithStartPosition> onPlaybackResumption(MediaSession s,ControllerInfo c){
            if(!playable(frequency,channel))return Futures.immediateFailedFuture(new IllegalStateException());
            return Futures.immediateFuture(new MediaSession.MediaItemsWithStartPosition(ImmutableList.of(item(area,frequency,channel,true)),0,C.TIME_UNSET));
        }
    }
    @Override public void onDestroy(){
        active=null;handler.removeCallbacksAndMessages(null);RadioWidget.update(this);
        guide.close();session.release();web.release();tuner.release();super.onDestroy();
    }
}
