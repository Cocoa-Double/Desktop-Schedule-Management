package personal.cocoa.nekoschedule;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.view.View;
import android.widget.RemoteViews;

import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Date;
import java.util.List;
import java.util.Locale;

/**
 * 홈 화면 위젯: 오늘의 일정과 할 일을 몇 줄 보여 주고, 누르면 앱을 엽니다. C#(MobileWidget)이 앱을 열 때마다 앞으로 7일 치 글을 넘겨 둡니다.
 *
 * 넘기는 글(줄마다 한 칸): "F|앱을 열어 주세요 글", 날마다 "D|yyyy-MM-dd|머리줄" 뒤에 "I|한 줄" 여러 개. 위젯은 오늘 날짜의 묶음을 고르고,
 * 7일 뒤처럼 묶음이 없으면 F 글을 보입니다. 날짜가 바뀌면 updatePeriodMillis(30분)마다 다시 그려 그날 묶음으로 넘어갑니다.
 * 글을 꾸미는 일(시각 표시, 언어)은 C# 이 다 하고 여기서는 줄만 놓습니다. 레이아웃·크기 정보는 빌드 때 AndroidManifestPatcher 가 res 에 넣습니다(R 대신 이름으로 찾음).
 */
public final class NekoWidget extends AppWidgetProvider {
    private static final String PREFS = "neko_widget";
    private static final String KEY = "payload";
    private static final int MAX_ITEMS = 6;
    private static final String APP_NAME = "Neko Schedule";

    /** 글을 저장하고 놓인 위젯을 모두 다시 그립니다. */
    public static void save(Context context, String payload) {
        SharedPreferences prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
        prefs.edit().putString(KEY, payload).apply();
        refreshAll(context);
    }

    public static void refreshAll(Context context) {
        AppWidgetManager manager = AppWidgetManager.getInstance(context);
        int[] ids = manager.getAppWidgetIds(new ComponentName(context, NekoWidget.class));
        for (int id : ids) {
            manager.updateAppWidget(id, build(context));
        }
    }

    @Override
    public void onUpdate(Context context, AppWidgetManager manager, int[] ids) {
        for (int id : ids) {
            manager.updateAppWidget(id, build(context));
        }
    }

    private static RemoteViews build(Context context) {
        String pkg = context.getPackageName();
        RemoteViews views = new RemoteViews(pkg, id(context, "layout", "neko_widget"));

        String payload = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString(KEY, "");
        String today = new SimpleDateFormat("yyyy-MM-dd", Locale.US).format(new Date());
        String fallback = APP_NAME;
        String header = null;
        List<String> items = new ArrayList<>();
        boolean inToday = false;
        for (String line : payload.split("\n")) {
            if (line.startsWith("F|")) {
                fallback = line.substring(2);
            } else if (line.startsWith("D|")) {
                String[] parts = line.split("\\|", 3);
                inToday = parts.length == 3 && today.equals(parts[1]);
                if (inToday) {
                    header = parts[2];
                }
            } else if (inToday && line.startsWith("I|")) {
                items.add(line.substring(2));
            }
        }

        if (header == null) {
            views.setTextViewText(id(context, "id", "neko_widget_header"), APP_NAME);
            items.clear();
            items.add(fallback);
        } else {
            views.setTextViewText(id(context, "id", "neko_widget_header"), header);
        }

        for (int i = 0; i < MAX_ITEMS; i++) {
            int viewId = id(context, "id", "neko_widget_item" + i);
            if (i < items.size()) {
                views.setTextViewText(viewId, items.get(i));
                views.setViewVisibility(viewId, View.VISIBLE);
            } else {
                views.setViewVisibility(viewId, View.GONE);
            }
        }

        Intent launch = context.getPackageManager().getLaunchIntentForPackage(pkg);
        if (launch != null) {
            PendingIntent open = PendingIntent.getActivity(context, 0, launch, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
            views.setOnClickPendingIntent(id(context, "id", "neko_widget_root"), open);
        }

        return views;
    }

    private static int id(Context context, String type, String name) {
        return context.getResources().getIdentifier(name, type, context.getPackageName());
    }
}
