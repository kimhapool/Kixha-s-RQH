package com.kixha.redradio;

import android.content.Context;
import android.net.Uri;
import androidx.media3.common.*;
import androidx.media3.datasource.DataSpec;
import androidx.media3.common.util.UnstableApi;
import org.json.*;
import org.jsoup.Jsoup;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.time.*;
import java.time.format.DateTimeFormatter;
import java.util.*;

@UnstableApi
final class Stations {
    final JSONArray names, sources, regions, channels, sites;
    final String screen;
    final int ytn;
    Stations(Context context) {
        try(InputStream in=context.getAssets().open("stations.json")){
            byte[] bytes=new byte[in.available()];
            new DataInputStream(in).readFully(bytes);
            JSONObject obj=new JSONObject(new String(bytes,StandardCharsets.UTF_8));
            names=obj.getJSONArray("names");
            ytn=find("YTN 라디오");
            sources=obj.getJSONArray("sources");
            channels=obj.getJSONArray("channels");
            regions=obj.getJSONArray("regions");
            sites=obj.getJSONArray("sites");
            JSONArray available=new JSONArray();
            for(int i=0;i<names.length();i++)available.put(has(i));
            obj.remove("sources");
            screen=obj.put("available",available).toString();
        } catch(Exception e){throw new IllegalStateException(e);}
    }
    private int find(String n){
        for(int i=0;i<names.length();i++)if(n.equals(names.optString(i)))return i;
        return -1;
    }
    boolean has(int i){return i>=0&&i<sources.length()&&!sources.optString(i).isEmpty();}
    boolean valid(int f){return (f>=875&&f<=1080)||(f<=-531&&f>=-1602&&f%9==0);}
    int at(int area,int f){
        JSONArray list=channels.optJSONArray(area);
        if(list==null)return -1;
        for(int i=0;i<list.length();i++){
            JSONArray row=list.optJSONArray(i);
            if(row.optInt(0)==f)return row.optInt(1);
        }
        return -1;
    }
    boolean matches(int area,int f,int index){
        if(!valid(f)||index<0||index>=names.length()||area<0||area>=regions.length())return false;
        return index==at(area,f);
    }
    static String dial(int f){return f<0?"AM "+(-f)+" kHz":String.format(Locale.ROOT,"FM %.1f MHz",f/10.0);}
    static String id(int a,int f,int i){return "radio:"+a+":"+f+":"+i;}
    int[] parse(String key){
        if("ytn-fm-945".equals(key))return new int[]{0,945,ytn};
        try{
            String[] v=key.split(":");
            if(v.length!=4||!"radio".equals(v[0]))return null;
            int a=Integer.parseInt(v[1]),f=Integer.parseInt(v[2]),i=Integer.parseInt(v[3]);
            if(matches(a,f,i))return new int[]{a,f,i};
        }catch(Exception ignored){}
        return null;
    }
    boolean hls(int i){
        String source=sources.optString(i);
        return source.contains(".m3u8")||dynamic(source);
    }
    private boolean dynamic(String u){
        return u.startsWith("https://cfpwwwapi.kbs.co.kr/")||u.startsWith("https://sminiplay.imbc.com/")||u.startsWith("https://apis.sbs.co.kr/")||u.startsWith("busan:");
    }
    Uri uri(int i){
        String u=sources.optString(i);
        return Uri.parse(dynamic(u)?"station://live/"+i:u);
    }
    // 재생 요청 시에만 방송사로부터 현재 생방송 주소를 받는다.
    DataSpec resolve(DataSpec spec) throws IOException{
        Uri u=spec.uri;
        if(!"station".equals(u.getScheme()))return spec;
        try{
            int i=Integer.parseInt(u.getLastPathSegment());
            String api=sources.getString(i),url;
            if(api.startsWith("busan:")){
                String day=LocalDate.now(ZoneId.of("Asia/Seoul")).format(DateTimeFormatter.ofPattern("yyMMdd",Locale.ROOT));
                StringBuilder code=new StringBuilder();
                for(char ch:day.toCharArray())code.append("qhsagbjcpd".charAt(ch-'0'));
                url="https://brook.bsmbc.com/live/BusanMBC_"+api.substring(6)+"_onairstream."+code+"/playlist.m3u8";
            }else{
                String response=Jsoup.connect(api).userAgent("KixhaRadio/2.0 Android").timeout(7500).maxBodySize(400000).ignoreContentType(true).execute().body().trim();
                url=api.contains("kbs.co.kr")?new JSONObject(response).getJSONArray("channel_item").getJSONObject(0).getString("service_url"):response;
            }
            Uri result=Uri.parse(url);
            if(!"https".equals(result.getScheme())||result.getHost()==null||result.getUserInfo()!=null||url.length()>4096)throw new IOException("Invalid station response");
            return spec.withUri(result);
        } catch(Exception e){throw new IOException("Station unavailable",e);}
    }
}
