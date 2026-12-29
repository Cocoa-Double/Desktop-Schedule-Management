package personal.cocoa.nekoschedule;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.util.Log;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;

/**
 * 일정 .ics 를 안드로이드 공유 시트로 보내고, 다른 앱에서 '열기'·'공유'로 받은 .ics 를 읽습니다. C#(MobileIcsShare)에서 부릅니다.
 *
 * 보낼 파일은 앱 캐시의 ics 폴더에 쓰고 IcsFileProvider 의 content:// 주소로 건넵니다(받는 앱에 읽기 권한만 잠깐 줌). 새로 보낼 때 지난 파일은 지웁니다.
 * 받을 때는 앱을 연 인텐트(ACTION_VIEW 의 data, ACTION_SEND 의 EXTRA_STREAM)에서 다른 앱의 content:// 만 읽고(file:// 과 이 앱 자신의 주소는 받지 않음), 다시 처리하지 않게 인텐트를 비웁니다.
 * 구글 로그인 딥링크(앱 스킴)는 건드리지 않습니다.
 */
public final class IcsShare {
    public static final String AUTHORITY_SUFFIX = ".icsfiles";
    public static final String FOLDER = "ics";

    private static final String TAG = "NekoSchedule";
    private static final int MAX_BYTES = 2 * 1024 * 1024;

    private IcsShare() {
    }

    /** 파일을 쓰고 공유 시트를 엽니다. 실패하면 false. */
    public static boolean share(Activity activity, String fileName, String text, String chooserTitle) {
        try {
            File folder = new File(activity.getCacheDir(), FOLDER);
            if (!folder.exists() && !folder.mkdirs()) {
                return false;
            }

            File[] old = folder.listFiles();
            if (old != null) {
                for (File file : old) {
                    //noinspection ResultOfMethodCallIgnored
                    file.delete();
                }
            }

            File file = new File(folder, fileName);
            try (OutputStream out = new FileOutputStream(file)) {
                out.write(text.getBytes(StandardCharsets.UTF_8));
            }

            Uri uri = Uri.parse("content://" + activity.getPackageName() + AUTHORITY_SUFFIX + "/" + Uri.encode(fileName));
            Intent send = new Intent(Intent.ACTION_SEND);
            send.setType("text/calendar");
            send.putExtra(Intent.EXTRA_STREAM, uri);
            send.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);

            Intent chooser = Intent.createChooser(send, chooserTitle);
            chooser.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            activity.startActivity(chooser);
            return true;
        } catch (Exception e) {
            Log.e(TAG, "ics share failed", e);
            return false;
        }
    }

    /** 앱을 연 인텐트가 받은 .ics 면 글을 돌려주고 인텐트를 비웁니다. 아니면 null. */
    @SuppressWarnings("deprecation")
    public static String takeIncoming(Activity activity) {
        Intent intent = activity.getIntent();
        if (intent == null) {
            return null;
        }

        Uri uri = null;
        String action = intent.getAction();
        if (Intent.ACTION_VIEW.equals(action)) {
            uri = intent.getData();
        } else if (Intent.ACTION_SEND.equals(action)) {
            uri = intent.getParcelableExtra(Intent.EXTRA_STREAM);
        }

        if (uri == null) {
            return null;
        }

        //== content:// 만 받는다. file:// 이나 이 앱 자신의 제공자 주소는 받지 않는다
        //== (다른 앱이 이 앱 권한으로 이 앱의 비공개 파일을 읽게 만드는 것을 막음)
        String scheme = uri.getScheme();
        String authority = uri.getAuthority();
        if (!"content".equals(scheme) || authority == null || authority.startsWith(activity.getPackageName())) {
            activity.setIntent(new Intent(activity, activity.getClass()));
            return null;
        }

        activity.setIntent(new Intent(activity, activity.getClass()));
        try (InputStream in = activity.getContentResolver().openInputStream(uri)) {
            if (in == null) {
                return null;
            }

            ByteArrayOutputStream buffer = new ByteArrayOutputStream();
            byte[] chunk = new byte[8192];
            int total = 0;
            int read;
            while ((read = in.read(chunk)) != -1) {
                total += read;
                if (total > MAX_BYTES) {
                    Log.w(TAG, "incoming ics too large");
                    return null;
                }

                buffer.write(chunk, 0, read);
            }

            return new String(buffer.toByteArray(), StandardCharsets.UTF_8);
        } catch (Exception e) {
            Log.e(TAG, "incoming ics read failed", e);
            return null;
        }
    }
}
