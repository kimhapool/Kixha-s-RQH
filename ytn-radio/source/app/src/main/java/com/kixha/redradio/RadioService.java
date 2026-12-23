package com.kixha.redradio;

import android.app.PendingIntent;
import android.content.Intent;
import android.os.*;
import android.util.Log;
import androidx.media3.common.*;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.exoplayer.ExoPlayer;
import androidx.media3.session.*;
import androidx.media3.session.MediaSession.ControllerInfo;
import com.google.common.collect.ImmutableList;
import com.google.common.util.concurrent.*;
import java.util.*;

@UnstableApi
public final class RadioService extends MediaLibraryService {
    static final String STREAM = "https://radiolive.ytn.co.kr/radio/_definst_/20211118_fmlive/playlist.m3u8";
    static final String ID = "ytn-fm-945";
    static RadioService active;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private MediaLibrarySession session;
    private ExoPlayer player;
    private byte[] cover;
    Guide guide;
    long timerEnd;
    int timerChoice;
    int retries;
    boolean retrying;
    String failed = "";
    private final Runnable retry = () -> {
        retrying = false;
        if (player.getPlayWhenReady()) {
            player.seekToDefaultPosition();
            player.prepare();
            player.play();
        }
    };
    private final Runnable tick = new Runnable(){
        public void run(){
            guide.update();
            if(timerEnd>0 && SystemClock.elapsedRealtime()>=timerEnd) {
                timer(0);
                player.pause();
            }
            handler.postDelayed(this, 1000);
        }
    };
    void timer(int minutes) {
        timerChoice = minutes;
        timerEnd = minutes>0 ? SystemClock.elapsedRealtime()+minutes*60000L : 0;
    }

    private MediaItem station(){
        MediaMetadata.Builder meta = new MediaMetadata.Builder()
                .setTitle(guide.now).setArtist("YTN 뉴스FM · 94.5 MHz")
                .setStation("YTN 라디오").setIsBrowsable(false).setIsPlayable(true)
                .setMediaType(MediaMetadata.MEDIA_TYPE_RADIO_STATION);
        if(cover!=null) meta.setArtworkData(cover, MediaMetadata.PICTURE_TYPE_FRONT_COVER);
        return new MediaItem.Builder().setMediaId(ID).setUri(STREAM)
                .setMimeType(MimeTypes.APPLICATION_M3U8).setMediaMetadata(meta.build()).build();
    }

    @Override public void onCreate(){
        super.onCreate();
        active=this;
        DefaultMediaNotificationProvider notifications = new DefaultMediaNotificationProvider.Builder(this).build();
        notifications.setSmallIcon(R.drawable.signal);
        setMediaNotificationProvider(notifications);
        try (var in = getAssets().open("cover.jpg"); var bytes = new java.io.ByteArrayOutputStream()){
            byte[] buf=new byte[8192];
            int n;
            while((n=in.read(buf))!=-1) bytes.write(buf,0,n);
            cover=bytes.toByteArray();
        }catch(Exception e){Log.w("RedRadio","Artwork unavailable",e);}
        player = new ExoPlayer.Builder(this)
                .setAudioAttributes(new AudioAttributes.Builder().setUsage(C.USAGE_MEDIA)
                        .setContentType(C.AUDIO_CONTENT_TYPE_SPEECH).build(),true)
                .setHandleAudioBecomingNoisy(true).setWakeMode(C.WAKE_MODE_NETWORK).build();
        guide = new Guide(this, () -> {
            if(player.getMediaItemCount()==1 && !guide.now.contentEquals(String.valueOf(player.getMediaItemAt(0).mediaMetadata.title))) {
                player.replaceMediaItem(0,station());
            }
        });
        player.setMediaItem(station());
        player.addListener(new Player.Listener(){
            @Override public void onIsPlayingChanged(boolean playing){
                if(playing) {retries=0;failed="";retrying=false;handler.removeCallbacks(retry);}
            }
            @Override public void onPlayWhenReadyChanged(boolean ready,int reason){
                if(!ready){
                    handler.removeCallbacks(retry);
                    retries=0;retrying=false;
                } else {
                    failed="";
                    if(player.getPlaybackState()==Player.STATE_IDLE)player.prepare();
                    else if(player.isCurrentMediaItemLive())player.seekToDefaultPosition();
                }
            }
            @Override public void onPlaybackStateChanged(int state){
                if(state==Player.STATE_ENDED && player.getPlayWhenReady()) reconnect();
            }
            @Override public void onPlayerError(PlaybackException e){
                Log.w("RedRadio",e.getErrorCodeName(),e);
                if(player.getPlayWhenReady()) reconnect();
            }
        });
        session = new MediaLibrarySession.Builder(this,player,new Library())
                .setSessionActivity(PendingIntent.getActivity(this,0,new Intent(this,MainActivity.class),
                        PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT)).build();
        tick.run();
    }
    void reconnect(){
        handler.removeCallbacks(retry);
        if(++retries>5){
            failed="연결 실패 · 재생을 눌러 다시 시도";
            retrying=false;
            player.pause();
            return;
        }
        retrying=true;
        handler.postDelayed(retry, Math.min(15000,1000L<<retries));
    }
    @Override public MediaLibrarySession onGetSession(ControllerInfo info){return session;}

    private final class Library implements MediaLibrarySession.Callback {
        private final MediaItem root = new MediaItem.Builder().setMediaId("root")
                .setMediaMetadata(new MediaMetadata.Builder().setTitle("YTN 라디오")
                        .setIsBrowsable(true).setIsPlayable(false).setMediaType(MediaMetadata.MEDIA_TYPE_FOLDER_RADIO_STATIONS)
                        .build()).build();
        @Override public ListenableFuture<LibraryResult<MediaItem>> onGetLibraryRoot(
                MediaLibrarySession s,ControllerInfo c,LibraryParams params){
            return Futures.immediateFuture(LibraryResult.ofItem(root,params));
        }
        @Override public ListenableFuture<LibraryResult<ImmutableList<MediaItem>>> onGetChildren(
                MediaLibrarySession s,ControllerInfo c,String parent,int page,int size,LibraryParams params){
            return Futures.immediateFuture(LibraryResult.ofItemList(
                    page==0 && parent.equals("root")?ImmutableList.of(station()):ImmutableList.of(),params));
        }
        @Override public ListenableFuture<LibraryResult<MediaItem>> onGetItem(
                MediaLibrarySession s,ControllerInfo c,String id){
            if (!id.equals(ID) && !id.equals("root"))return Futures.immediateFuture(LibraryResult.ofError(-3));
            return Futures.immediateFuture(LibraryResult.ofItem(id.equals("root")?root:station(),null));
        }
        @Override public ListenableFuture<List<MediaItem>> onAddMediaItems(
                MediaSession s,ControllerInfo c,List<MediaItem> items){
            return Futures.immediateFuture(ImmutableList.of(station()));
        }
        @Override public ListenableFuture<MediaSession.MediaItemsWithStartPosition> onPlaybackResumption(
                MediaSession s,ControllerInfo c){
            return Futures.immediateFuture(new MediaSession.MediaItemsWithStartPosition(ImmutableList.of(station()),0,C.TIME_UNSET));
        }
    }
    @Override public void onDestroy(){
        handler.removeCallbacksAndMessages(null);
        active=null;
        guide.close();
        session.release();
        player.release();
        super.onDestroy();
    }
}
