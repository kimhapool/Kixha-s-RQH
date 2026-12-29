package com.kixha.redradio;

import android.content.Context;
import android.content.SharedPreferences;
import org.json.JSONArray;
import java.util.ArrayList;
import java.util.List;

// 같은 주파수도 지역이 다르면 별도로 보관한다.
final class Favorites {
    private final SharedPreferences prefs;
    private final Stations book;
    private final List<int[]> list=new ArrayList<>();
    Favorites(Context context,Stations stations) {
        prefs=context.getSharedPreferences("radio2",Context.MODE_PRIVATE);
        book=stations;
        try {
            JSONArray saved=new JSONArray(prefs.getString("favorites","[]"));
            for(int n=0;n<saved.length();n++){
                JSONArray row=saved.optJSONArray(n);
                if(row==null)continue;
                int a=row.optInt(0,-1),f=row.optInt(1),i=book.at(a,f);
                if(valid(a,f,i)&&find(a,f)<0)list.add(new int[]{a,f,i});
            }
        } catch(Exception ignored){}
    }
    private boolean valid(int a,int f,int i){
        return a>=0&&a<book.regions.length()&&book.valid(f)&&(book.matches(a,f,i)||(i==-1&&f>0&&book.at(a,f)==-1));
    }
    private int find(int area,int f){
        for(int k=0;k<list.size();k++){
            int[] v=list.get(k);
            if(v[0]==area&&v[1]==f)return k;
        }
        return -1;
    }
    boolean contains(int a,int f){return find(a,f)>=0;}
    // 0 해제, 1 추가, 2 맨 앞으로
    void change(int a,int f,int op,boolean fm){
        int i=book.at(a,f),k=find(a,f);
        if(!valid(a,f,i)||(fm&&f<0)||op<0||op>2)return;
        if(op==1){
            if(k>=0||(!fm&&i<0))return;
            list.add(new int[]{a,f,i});
        }else{
            if(k<0)return;
            int[] entry=list.remove(k);
            if(op==2)list.add(0,entry);
        }
        prefs.edit().putString("favorites",rows(false).toString()).apply();
    }
    boolean swap(int a,int f,int otherArea,int otherFrequency,boolean fm){
        int first=find(a,f),second=find(otherArea,otherFrequency);
        if(first<0||second<0||first==second||fm&&(f<0||otherFrequency<0))return false;
        java.util.Collections.swap(list,first,second);
        prefs.edit().putString("favorites",rows(false).toString()).apply();
        return true;
    }
    JSONArray rows(boolean fm){
        JSONArray out=new JSONArray();
        for(int[] v:list)if(!fm||v[1]>0)out.put(new JSONArray().put(v[0]).put(v[1]).put(v[2]));
        return out;
    }
}
