package com.kixha.redradio;

import android.content.Context;
import android.content.SharedPreferences;
import org.jsoup.Jsoup;
import org.jsoup.nodes.Element;
import org.json.JSONArray;
import org.json.JSONObject;
import java.time.*;
import java.util.*;
import java.util.concurrent.*;
import android.os.*;

final class Guide {
    private final ExecutorService io = Executors.newSingleThreadExecutor();
    private final Handler ui = new Handler(Looper.getMainLooper());
    private final ZoneId zone = ZoneId.of("Asia/Seoul");
    private final SharedPreferences cache;
    private final Runnable changed;
    private boolean closed, loading;
    private long refreshAt;
    private String day = "";
    JSONArray entries = new JSONArray();
    int position = -1;
    String now = "YTN 뉴스FM";

    Guide(Context context, Runnable changed) {
        this.changed = changed;
        cache = context.getSharedPreferences("guide", Context.MODE_PRIVATE);
    }

    void update() {
        LocalDateTime time = LocalDateTime.now(zone);
        String key = time.toLocalDate().toString();
        if (!day.equals(key)) {
            day = key;
            entries = new JSONArray();
            if (key.equals(cache.getString("date",""))) {
                try { entries = new JSONArray(cache.getString("entries","[]")); }
                catch(Exception ignored) {}
            }
            refreshAt = 0;
            position = -1;
            now = "YTN 뉴스FM";
            changed.run();
        }
        int minute = time.getHour()*60 + time.getMinute(), index = -1;
        for (int i=0; i<entries.length(); i++) {
            if (entries.optJSONObject(i).optInt("minute") <= minute) index = i;
        }
        if (position != index) {
            position = index;
            now = index < 0 ? "YTN 뉴스FM" : entries.optJSONObject(index).optString("title");
            changed.run();
        }
        if (!loading && SystemClock.elapsedRealtime() >= refreshAt) fetch();
    }

    void fetch() {
        if (loading || closed) return;
        loading = true;
        String date = day;
        io.execute(() -> {
            JSONArray rows = new JSONArray();
            for (int offset=0;offset<2;offset++) {
                try {
                    LocalDate local = LocalDate.parse(date).plusDays(offset);
                    var doc = Jsoup.connect("https://m.radio.ytn.co.kr/timetable.php?ymd="+local)
                            .userAgent("KixhaRadio/1.0 Android").timeout(6500).get();
                    if (!java.util.regex.Pattern.compile(local.getYear()+"년[ ]*0?"+local.getMonthValue()+"월[ ]*0?"+local.getDayOfMonth()+"일").matcher(doc.text()).find()) break;
                    for (Element row : doc.select("li.t_list")) {
                        String label = row.select("span.time").text();
                        if (!label.matches("[0-2][0-9]:[0-5][0-9]")) continue;
                        LocalTime t = LocalTime.parse(label);
                        row.select("span.time,span.onair").remove();
                        boolean repeat = row.selectFirst(".rerun")!=null;
                        row.select(".rerun").remove();
                        String name = row.text().trim();
                        if (name.isEmpty()) continue;
                        if (repeat) name += " (재)";
                        rows.put(new JSONObject().put("time",label).put("title",name)
                                .put("minute",offset*1440+t.getHour()*60+t.getMinute()));
                        if (offset==1) break;
                    }
                    if(rows.length()==0) break;
                } catch (Exception ignored) {break;}
            }
            ui.post(() -> {
                if (closed) return;
                loading = false;
                if (!date.equals(day)) {update();return;}
                refreshAt = SystemClock.elapsedRealtime() + (rows.length()>3?1800000:60000);
                if (rows.length()>3) {
                    entries=rows;
                    cache.edit().putString("date",date).putString("entries",rows.toString()).apply();
                    position = -1;
                    update();
                }
                changed.run();
            });
        });
    }

    void close(){ closed=true; io.shutdownNow(); }
}
