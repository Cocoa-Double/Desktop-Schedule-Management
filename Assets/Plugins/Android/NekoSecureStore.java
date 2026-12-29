package personal.cocoa.nekoschedule;

import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import android.util.Log;

import java.nio.charset.StandardCharsets;
import java.security.KeyStore;

import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

/**
 * 작은 비밀 글(구글 토큰·동기화 비밀번호)을 안드로이드 Keystore 의 AES-GCM 키로 암호화합니다. C#(AndroidKeystoreProtector)에서 부릅니다.
 *
 * 키는 Keystore 안에서 만들고 밖으로 꺼낼 수 없어, 앱 데이터를 백업이나 다른 경로로 꺼내도 이 기기 밖에서는 열리지 않습니다.
 * 결과는 base64(12바이트 IV + 암호문·태그)입니다. 실패하면 null 을 돌려주고 C# 이 예전 방식으로 둡니다. 별칭(ALIAS)을 바꾸면 저장된 값을 못 엽니다.
 */
public final class NekoSecureStore {
    private static final String TAG = "NekoSchedule";
    private static final String KEYSTORE = "AndroidKeyStore";
    private static final String ALIAS = "neko_schedule_secrets_v1";
    private static final String TRANSFORMATION = "AES/GCM/NoPadding";
    private static final int IV_LENGTH = 12;
    private static final int TAG_BITS = 128;

    private NekoSecureStore() {
    }

    /** UTF-8 글 → base64(IV + 암호문). */
    public static String encrypt(String plain) {
        try {
            Cipher cipher = Cipher.getInstance(TRANSFORMATION);
            cipher.init(Cipher.ENCRYPT_MODE, getOrCreateKey());
            byte[] iv = cipher.getIV();
            byte[] sealed = cipher.doFinal(plain.getBytes(StandardCharsets.UTF_8));
            byte[] output = new byte[iv.length + sealed.length];
            System.arraycopy(iv, 0, output, 0, iv.length);
            System.arraycopy(sealed, 0, output, iv.length, sealed.length);
            return Base64.encodeToString(output, Base64.NO_WRAP);
        } catch (Exception e) {
            Log.w(TAG, "Keystore 암호화 실패: " + e.getClass().getSimpleName());
            return null;
        }
    }

    /** base64(IV + 암호문) → UTF-8 글. 열 수 없으면 null. */
    public static String decrypt(String payload) {
        try {
            byte[] input = Base64.decode(payload, Base64.NO_WRAP);
            if (input.length <= IV_LENGTH) {
                return null;
            }

            Cipher cipher = Cipher.getInstance(TRANSFORMATION);
            cipher.init(Cipher.DECRYPT_MODE, getOrCreateKey(), new GCMParameterSpec(TAG_BITS, input, 0, IV_LENGTH));
            byte[] plain = cipher.doFinal(input, IV_LENGTH, input.length - IV_LENGTH);
            return new String(plain, StandardCharsets.UTF_8);
        } catch (Exception e) {
            Log.w(TAG, "Keystore 복호화 실패: " + e.getClass().getSimpleName());
            return null;
        }
    }

    private static SecretKey getOrCreateKey() throws Exception {
        KeyStore keyStore = KeyStore.getInstance(KEYSTORE);
        keyStore.load(null);
        if (keyStore.containsAlias(ALIAS)) {
            return (SecretKey) keyStore.getKey(ALIAS, null);
        }

        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, KEYSTORE);
        generator.init(new KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build());
        return generator.generateKey();
    }
}
