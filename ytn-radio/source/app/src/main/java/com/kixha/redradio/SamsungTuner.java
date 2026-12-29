package com.kixha.redradio;

import android.content.*;
import android.media.*;
import android.os.*;
import androidx.media3.common.*;
import androidx.media3.common.util.UnstableApi;
import com.google.common.util.concurrent.Futures;
import com.google.common.util.concurrent.ListenableFuture;
import java.util.*;
import java.util.concurrent.*;

// 삼성 FMPlayer 호환 경로. 플랫폼에서 거부한 호출은 재시도하거나 우회하지 않는다.
@UnstableApi
final class SamsungTuner extends SimpleBasePlayer {
    static final String TYPE="com.samsung.android.media.fmradio.internal.IFMPlayer";
    private final RadioService host;
    private final AudioManager audio;
    private final ExecutorService io=Executors.newSingleThreadExecutor();
    private final Handler main=new Handler(Looper.getMainLooper());
    private final AudioFocusRequest focus;
    private IBinder port;
    private boolean owned,wants,tuning,closed;
    private volatile int serial;
    int readback;
    String error="";
    private final Commands commands=new Commands.Builder().addAll(COMMAND_PLAY_PAUSE,COMMAND_PREPARE,
            COMMAND_STOP,COMMAND_GET_CURRENT_MEDIA_ITEM,COMMAND_GET_METADATA,COMMAND_GET_TIMELINE,
            COMMAND_SET_MEDIA_ITEM,COMMAND_CHANGE_MEDIA_ITEMS,COMMAND_RELEASE).build();
    SamsungTuner(RadioService service){
        super(Looper.getMainLooper());
        host=service;
        audio=host.getSystemService(AudioManager.class);
        focus=new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN)
                .setAudioAttributes(new android.media.AudioAttributes.Builder().setUsage(android.media.AudioAttributes.USAGE_MEDIA)
                        .setContentType(android.media.AudioAttributes.CONTENT_TYPE_MUSIC).build())
                .setOnAudioFocusChangeListener(change->{if(change<0&&wants)request(false);},main).build();
    }
    @Override protected State getState(){
        MediaItem item=host.item(host.area,host.frequency,host.channel,true);
        return new State.Builder().setAvailableCommands(commands)
            .setPlaylist(Collections.singletonList(new MediaItemData.Builder(item.mediaId).setMediaItem(item).setIsDynamic(true).build()))
            .setCurrentMediaItemIndex(0).setPlayWhenReady(wants,PLAY_WHEN_READY_CHANGE_REASON_USER_REQUEST)
            .setPlaybackState(tuning?STATE_BUFFERING:STATE_READY).build();
    }
    void changed(){if(!closed){invalidateState();host.widgetChanged();}}
    boolean hasHeadphones(){
        for(AudioDeviceInfo device:audio.getDevices(AudioManager.GET_DEVICES_OUTPUTS)){
            switch(device.getType()){
                case AudioDeviceInfo.TYPE_USB_HEADSET:case AudioDeviceInfo.TYPE_USB_DEVICE:
                case AudioDeviceInfo.TYPE_WIRED_HEADPHONES:case AudioDeviceInfo.TYPE_WIRED_HEADSET:return true;
            }
        }
        return false;
    }
    private long call(int op,long arg) throws Exception{
        Parcel data=Parcel.obtain(),result=Parcel.obtain();
        try{
            data.writeInterfaceToken(TYPE);
            if(op==3)data.writeLong(arg);
            if(!port.transact(op,data,result,0))throw new UnsupportedOperationException();
            result.readException();
            if(op==3)return 0;
            if(result.dataAvail()<(op==11?8:4))throw new UnsupportedOperationException();
            return op==11?result.readLong():result.readInt();
        }finally{result.recycle();data.recycle();}
    }
    private void connect()throws Exception{
        if(port!=null&&port.isBinderAlive())return;
        Object service=Class.forName("android.os.ServiceManager").getMethod("getService",String.class).invoke(null,"FMPlayer");
        if(!(service instanceof IBinder) || !TYPE.equals(((IBinder)service).getInterfaceDescriptor()))throw new UnsupportedOperationException();
        port=(IBinder)service;
    }
    private void shutdownRadio(){
        if(owned)try{call(6,0);}catch(Exception ignored){}
        owned=false;
    }
    void request(boolean play){
        if(closed)return;
        main.removeCallbacks(poll);
        final int token=++serial, f=host.frequency;
        readback=0; error=""; wants=false;tuning=false;
        if(play){
            if(f<875||f>1080)error="내장 FM은 87.5~108.0 MHz만 지원합니다";
            else if(!"samsung".equalsIgnoreCase(Build.MANUFACTURER))error="삼성 FM 수신기를 찾을 수 없습니다";
            else if(!hasHeadphones())error="FM 지원 USB-C 이어폰을 연결하세요";
            else if(audio.requestAudioFocus(focus)!=AudioManager.AUDIOFOCUS_REQUEST_GRANTED)error="다른 오디오를 종료한 후 다시 시도하세요";
            else {wants=true;tuning=true;}
        }
        changed();
        if(!wants){
            audio.abandonAudioFocusRequest(focus);
            io.execute(this::shutdownRadio);
            return;
        }
        io.execute(()->{
            try{
                if(token!=serial)return;
                connect();
                if(!owned&&call(7,0)!=0)throw new IllegalStateException("삼성 라디오를 종료하고 다시 시도하세요");
                if(!owned){
                    if(call(4,0)==0)throw new IllegalStateException("FM 수신기를 켜지 못했습니다");
                    owned=true;
                }
                if(token!=serial)return;
                call(3,f*100L);
                for(int count=0; count<12 && token==serial;count++){
                    Thread.sleep(120);
                    if(call(7,0)!=0 && call(11,0)==f*100L){
                        main.post(()->{if(token==serial){readback=f;tuning=false;changed();main.postDelayed(poll,2500);}});
                        return;
                    }
                }
                if(token==serial)throw new IllegalStateException("수신기에서 주파수를 확인하지 못했습니다");
            }catch(Exception e){
                if(token!=serial)return;
                shutdownRadio();
                String reason=e instanceof IllegalStateException && e.getMessage()!=null && e.getMessage().matches(".*[가-힣].*")?e.getMessage():"이 기기에서 FM 직접 제어가 허용되지 않습니다";
                main.post(()->{if(token==serial){wants=false;tuning=false;error=reason;audio.abandonAudioFocusRequest(focus);changed();}});
            }
        });
    }
    private final Runnable poll=this::monitor;
    private void monitor(){
        if(!wants||readback==0||closed)return;
        int token=serial, current=readback;
        boolean attached=hasHeadphones();
        io.execute(()->{
            boolean ok=false;
            try{ok=attached&&call(7,0)!=0&&call(11,0)==current*100L;}catch(Exception ignored){}
            boolean live=ok;
            main.post(()->{
                if(serial!=token)return;
                if(live)main.postDelayed(poll,2500);
                else{request(false);error=attached?"FM 수신 상태가 바뀌었습니다":"FM 지원 이어폰을 연결하세요";changed();}
            });
        });
    }
    @Override protected ListenableFuture<?> handleSetPlayWhenReady(boolean yes){request(yes);return Futures.immediateVoidFuture();}
    @Override protected ListenableFuture<?> handlePrepare(){return Futures.immediateVoidFuture();}
    @Override protected ListenableFuture<?> handleStop(){request(false);return Futures.immediateVoidFuture();}
    @Override protected ListenableFuture<?> handleSetMediaItems(List<MediaItem> items,int start,long ms){
        if(!items.isEmpty()){
            int[] p=host.book.parse(items.get(0).mediaId);
            if(p!=null&&p[1]>0)host.select(p[0],p[1],p[2],wants);
        }
        return Futures.immediateVoidFuture();
    }
    @Override protected ListenableFuture<?> handleRelease(){
        closed=true;serial++;main.removeCallbacksAndMessages(null);
        audio.abandonAudioFocusRequest(focus);io.execute(this::shutdownRadio);io.shutdown();
        return Futures.immediateVoidFuture();
    }
}
