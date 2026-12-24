package dev.allofus.fusioncore;

import android.content.Intent;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Environment;
import android.provider.Settings;
import android.widget.Button;
import android.widget.TextView;
import android.widget.Toast;

import androidx.appcompat.app.AppCompatActivity;

/**
 * Tela inicial do Prestigio Host Mods: substitui a lista genérica de jogos do Fusion Core
 * por uma tela só sobre o Among Us, explicando os mods e com um único botão para jogar.
 *
 * Também pede, antes de jogar, a permissão de "acesso a todos os arquivos", que o Fusion
 * Core precisa para ler/gravar a pasta FusionCore no armazenamento. Como este app tem um
 * nome interno diferente do Fusion Core original, essa permissão começa sempre desligada,
 * mesmo que o Fusion Core original já a tivesse.
 */
public class PrestigioHomeActivity extends AppCompatActivity {

    public static final String AMONG_US_PACKAGE = "com.innersloth.spacemafia";
    private static final int PEDIDO_ARMAZENAMENTO = 9001;

    private Button botaoJogar;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_prestigio_home);

        botaoJogar = findViewById(R.id.prestigio_botao_jogar);
        Button instalar = findViewById(R.id.prestigio_botao_playstore);

        boolean instalado = estaInstalado(AMONG_US_PACKAGE);
        TextView status = findViewById(R.id.prestigio_status_texto);
        if (instalado) {
            status.setText(getString(R.string.prestigio_status_ok));
            instalar.setVisibility(android.view.View.GONE);
        } else {
            status.setText(getString(R.string.prestigio_status_faltando));
            instalar.setVisibility(android.view.View.VISIBLE);
            instalar.setOnClickListener(v -> abrirPlayStore());
        }
        botaoJogar.setEnabled(instalado);

        botaoJogar.setOnClickListener(v -> {
            if (!temAcessoATodosOsArquivos()) {
                Toast.makeText(this, getString(R.string.prestigio_permissao_arquivos), Toast.LENGTH_LONG).show();
                pedirAcessoATodosOsArquivos();
                return;
            }
            abrirAmongUs();
        });
    }

    @Override
    protected void onResume() {
        super.onResume();
        // Volta da tela de permissão: se concedeu, já abre o jogo direto.
        if (botaoJogar != null && botaoJogar.isEnabled() && temAcessoATodosOsArquivos() && _pedindoPermissao) {
            _pedindoPermissao = false;
            abrirAmongUs();
        }
    }

    private boolean _pedindoPermissao = false;

    private boolean temAcessoATodosOsArquivos() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return true;
        return Environment.isExternalStorageManager();
    }

    private void pedirAcessoATodosOsArquivos() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return;
        _pedindoPermissao = true;
        try {
            Intent intent = new Intent(Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION);
            intent.setData(Uri.parse("package:" + getPackageName()));
            startActivityForResult(intent, PEDIDO_ARMAZENAMENTO);
        } catch (Exception e) {
            startActivityForResult(new Intent(Settings.ACTION_MANAGE_ALL_FILES_ACCESS_PERMISSION), PEDIDO_ARMAZENAMENTO);
        }
    }

    private void abrirAmongUs() {
        Intent intent = new Intent(this, BootstrapActivity.class);
        intent.putExtra(BootstrapActivity.EXTRA_TARGET_PACKAGE, AMONG_US_PACKAGE);
        intent.putExtra(BootstrapActivity.EXTRA_USE_ORIGINAL_LIBUNITY, false);
        intent.putExtra(BootstrapActivity.EXTRA_USE_IL2CPP2MONO, false);
        startActivity(intent);
    }

    private boolean estaInstalado(String pacote) {
        try {
            getPackageManager().getApplicationInfo(pacote, 0);
            return true;
        } catch (PackageManager.NameNotFoundException e) {
            return false;
        }
    }

    private void abrirPlayStore() {
        try {
            startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("market://details?id=" + AMONG_US_PACKAGE)));
        } catch (Exception e) {
            startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("https://play.google.com/store/apps/details?id=" + AMONG_US_PACKAGE)));
        }
    }
}
