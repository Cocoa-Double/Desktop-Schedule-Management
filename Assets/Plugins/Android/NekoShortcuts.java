package personal.cocoa.nekoschedule;

import android.app.Activity;
import android.content.Intent;
import android.content.pm.ShortcutInfo;
import android.content.pm.ShortcutManager;
import android.graphics.drawable.Icon;
import android.os.Build;
import android.util.Log;

import java.util.ArrayList;
import java.util.List;

/**
 * 앱 아이콘을 길게 누르면 나오는 바로가기(새 일정·새 할 일·새 메모)를 놓고, 그 바로가기로 앱이 열렸는지 알려 줍니다. C#(MobileShortcuts)에서 부릅니다.
 *
 * 바로가기는 동적 바로가기(ShortcutManager, 안드로이드 7.1+)라 매니페스트나 리소스가 필요 없고, 이름은 앱 언어로 C# 이 넘깁니다.
 * 바로가기 인텐트는 이 앱 액티비티에 ACTION_PREFIX + 이름(NEW_SCHEDULE 등)을 실어 엽니다. 읽은 뒤에는 다시 처리하지 않게 인텐트를 비웁니다.
 */
public final class NekoShortcuts {
    public static final String ACTION_PREFIX = "personal.cocoa.nekoschedule.action.";

    private static final String TAG = "NekoSchedule";

    private NekoShortcuts() {
    }

    /** ids 와 labels 는 같은 순서. 이름이 바뀌면 다시 불러 덮어씁니다. */
    public static void set(Activity activity, String[] ids, String[] labels) {
        if (Build.VERSION.SDK_INT < 25 || ids == null || labels == null || ids.length != labels.length) {
            return;
        }

        try {
            ShortcutManager manager = activity.getSystemService(ShortcutManager.class);
            if (manager == null) {
                return;
            }

            Icon icon = Icon.createWithResource(activity, activity.getApplicationInfo().icon);
            List<ShortcutInfo> shortcuts = new ArrayList<>();
            for (int i = 0; i < ids.length; i++) {
                Intent intent = new Intent(activity, activity.getClass());
                intent.setAction(ACTION_PREFIX + ids[i]);
                intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
                shortcuts.add(new ShortcutInfo.Builder(activity, ids[i])
                        .setShortLabel(labels[i])
                        .setIcon(icon)
                        .setIntent(intent)
                        .setRank(i)
                        .build());
            }

            manager.setDynamicShortcuts(shortcuts);
        } catch (Exception e) {
            Log.e(TAG, "shortcuts failed", e);
        }
    }

    /** 앱을 연 인텐트가 바로가기면 그 이름(NEW_SCHEDULE 등)을 돌려주고 인텐트를 비웁니다. 아니면 null. */
    public static String takeAction(Activity activity) {
        Intent intent = activity.getIntent();
        String action = intent != null ? intent.getAction() : null;
        if (action == null || !action.startsWith(ACTION_PREFIX)) {
            return null;
        }

        activity.setIntent(new Intent(activity, activity.getClass()));
        return action.substring(ACTION_PREFIX.length());
    }
}
