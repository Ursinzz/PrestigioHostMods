package dev.allofus.fusioncore;

import android.content.Intent;
import android.content.pm.ApplicationInfo;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.os.Bundle;
import android.widget.Button;
import android.widget.TextView;

import androidx.appcompat.app.AppCompatActivity;

/**
 * Tela inicial do Prestigio Host Mods: substitui a lista genérica de jogos do Fusion Core
 * por uma tela só sobre o Among Us, explicando os mods e com um único botão para jogar.
 */
public class PrestigioHomeActivity extends AppCompatActivity {

    public static final String AMONG_US_PACKAGE = "com.innersloth.spacemafia";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_prestigio_home);

        TextView status = findViewById(R.id.prestigio_status_texto);
        Button jogar = findViewById(R.id.prestigio_botao_jogar);
        Button instalar = findViewById(R.id.prestigio_botao_playstore);

        boolean instalado = estaInstalado(AMONG_US_PACKAGE);
        if (instalado) {
            status.setText(getString(R.string.prestigio_status_ok));
            jogar.setEnabled(true);
            instalar.setVisibility(android.view.View.GONE);
        } else {
            status.setText(getString(R.string.prestigio_status_faltando));
            jogar.setEnabled(false);
            instalar.setVisibility(android.view.View.VISIBLE);
            instalar.setOnClickListener(v -> abrirPlayStore());
        }

        jogar.setOnClickListener(v -> {
            Intent intent = new Intent(this, BootstrapActivity.class);
            intent.putExtra(BootstrapActivity.EXTRA_TARGET_PACKAGE, AMONG_US_PACKAGE);
            startActivity(intent);
        });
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
