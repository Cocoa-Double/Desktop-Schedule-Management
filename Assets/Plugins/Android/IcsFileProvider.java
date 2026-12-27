package personal.cocoa.nekoschedule;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileNotFoundException;
import java.io.IOException;

/**
 * 공유 시트로 보낼 .ics 를 다른 앱이 읽게 해 주는 읽기 전용 제공자입니다(androidx FileProvider 없이).
 *
 * 앱 캐시의 ics 폴더 안 파일만 내주고, 폴더 밖을 가리키는 주소(../ 등)는 거부합니다. 매니페스트에는 exported=false, grantUriPermissions=true 로 들어가
 * 공유할 때 받는 앱에만 잠깐 읽기 권한이 갑니다(AndroidManifestPatcher 가 빌드 때 넣음).
 */
public final class IcsFileProvider extends ContentProvider {
    @Override
    public boolean onCreate() {
        return true;
    }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        if (mode == null || !mode.startsWith("r") || mode.contains("w")) {
            throw new SecurityException("read only");
        }

        return ParcelFileDescriptor.open(resolve(uri), ParcelFileDescriptor.MODE_READ_ONLY);
    }

    //== 메일·메신저 앱이 파일 이름과 크기를 물어본다
    @Override
    public Cursor query(Uri uri, String[] projection, String selection, String[] selectionArgs, String sortOrder) {
        File file;
        try {
            file = resolve(uri);
        } catch (FileNotFoundException e) {
            return null;
        }

        String[] columns = projection != null ? projection : new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE };
        MatrixCursor cursor = new MatrixCursor(columns, 1);
        Object[] row = new Object[columns.length];
        for (int i = 0; i < columns.length; i++) {
            if (OpenableColumns.DISPLAY_NAME.equals(columns[i])) {
                row[i] = file.getName();
            } else if (OpenableColumns.SIZE.equals(columns[i])) {
                row[i] = file.length();
            }
        }

        cursor.addRow(row);
        return cursor;
    }

    @Override
    public String getType(Uri uri) {
        return "text/calendar";
    }

    @Override
    public Uri insert(Uri uri, ContentValues values) {
        throw new UnsupportedOperationException();
    }

    @Override
    public int delete(Uri uri, String selection, String[] selectionArgs) {
        throw new UnsupportedOperationException();
    }

    @Override
    public int update(Uri uri, ContentValues values, String selection, String[] selectionArgs) {
        throw new UnsupportedOperationException();
    }

    private File resolve(Uri uri) throws FileNotFoundException {
        String name = uri.getLastPathSegment();
        if (name == null || getContext() == null) {
            throw new FileNotFoundException();
        }

        try {
            File folder = new File(getContext().getCacheDir(), IcsShare.FOLDER).getCanonicalFile();
            File file = new File(folder, name).getCanonicalFile();
            if (!folder.equals(file.getParentFile()) || !file.isFile()) {
                throw new FileNotFoundException();
            }

            return file;
        } catch (IOException e) {
            throw new FileNotFoundException();
        }
    }
}
