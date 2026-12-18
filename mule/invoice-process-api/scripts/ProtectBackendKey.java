import com.mulesoft.modules.configuration.properties.api.EncryptionAlgorithm;
import com.mulesoft.modules.configuration.properties.api.EncryptionMode;
import com.mulesoft.modules.configuration.properties.internal.jce.factories.SymmetricEncrypterBuilder;
import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardOpenOption;
import java.util.Arrays;
import java.util.Base64;

// Avviato da Protect-BackendApiKey.ps1 con i due valori sullo standard input.
class ProtectBackendKey {
    public static void main(String[] args) throws Exception {
        var input = new BufferedReader(new InputStreamReader(System.in, StandardCharsets.UTF_8));
        String key = input.readLine();
        String apiKey = input.readLine();
        if (key == null || !key.matches("[A-Za-z0-9+/]{32}") ||
                apiKey == null || apiKey.isBlank() || apiKey.equals(key) || input.readLine() != null) {
            throw new IllegalArgumentException("Servono due chiavi valide e distinte.");
        }

        // Stesso modulo e stessi parametri di Secure Properties nel runtime Mule.
        var cipher = new SymmetricEncrypterBuilder(EncryptionAlgorithm.AES)
                .using(EncryptionMode.GCM).useRandomIVs(true).forKey(key).build();
        byte[] plain = apiKey.getBytes(StandardCharsets.UTF_8);
        byte[] encrypted = cipher.encrypt(plain);
        if (!Arrays.equals(plain, cipher.decrypt(encrypted))) {
            throw new IllegalStateException("Verifica della cifratura fallita.");
        }

        String value = Base64.getEncoder().encodeToString(encrypted);
        Files.writeString(Path.of(args[0]), "backend:\n  apiKey: \"![" + value + "]\"\n",
                StandardCharsets.UTF_8, StandardOpenOption.CREATE_NEW);
    }
}
