#!/usr/bin/env python3
"""Aplica as mudancas do Prestigio no codigo do Fusion Core (GPL v3).
Uso: python3 aplicar_prestigio.py <pasta_do_fusioncore> <PrestigioMods.zip>"""
import os, re, shutil, sys, glob

if len(sys.argv) < 3:
    sys.exit("uso: aplicar_prestigio.py <pasta_fusioncore> <PrestigioMods.zip>")
fusion, plug_zip = sys.argv[1], sys.argv[2]
aqui = os.path.dirname(os.path.abspath(__file__))
run = os.environ.get("GITHUB_RUN_NUMBER", "1")

def ler(p):
    with open(p, encoding="utf-8") as f: return f.read()
def gravar(p, s):
    with open(p, "w", encoding="utf-8") as f: f.write(s)
def trocar(p, antigo, novo, obrigatorio=True):
    s = ler(p)
    if antigo not in s:
        if obrigatorio:
            sys.exit("ERRO: nao achei este trecho em %s:\n  %s" % (p, antigo))
        return
    gravar(p, s.replace(antigo, novo, 1))

app = os.path.join(fusion, "fusionApp")
res = os.path.join(app, "src", "main", "res")
java = os.path.join(app, "src", "main", "java", "dev", "allofus", "fusioncore")

# 1) id do aplicativo e versao
g = os.path.join(app, "build.gradle.kts")
trocar(g, 'applicationId = "dev.allofus.fusioncore"', 'applicationId = "com.prestigio.hostmods"')
trocar(g, "versionCode = 1", "versionCode = %s" % run)
trocar(g, 'versionName = "0.0.1"', 'versionName = "0.1.0"')

# 2) nome do aplicativo (todos os idiomas)
n = 0
for f in glob.glob(os.path.join(res, "values*", "strings.xml")):
    s = ler(f)
    novo = re.sub(r'(<string name="app_name">)[^<]*(</string>)', r"\1Prestigio Host Mods\2", s)
    if novo != s:
        gravar(f, novo); n += 1
if n == 0: sys.exit("ERRO: nao achei app_name nos strings.xml")

# 3) icones do app
for nome in ("ic_launcher_foreground.png", "ic_launcher_background.png", "app_icon.png"):
    shutil.copyfile(os.path.join(aqui, "icone", nome), os.path.join(res, "mipmap-mdpi", nome))

# 3b) icones dos mods, usados na tela inicial
os.makedirs(os.path.join(res, "drawable"), exist_ok=True)
for nome in ("mod_primeiro_votar.png", "mod_tudo_meta.png"):
    shutil.copyfile(os.path.join(aqui, "drawable", nome), os.path.join(res, "drawable", nome))

# 4) copiar nossos plugins para a pasta plugins toda vez que o jogo abre
boot = os.path.join(java, "BootstrapActivity.java")
alvo = 'Utilities.extractZipFromAssets(appContext, "BepInEx-arm64.zip", bepInExDir, "config/");'
trocar(boot, alvo, alvo + "\n"
       "            // Prestigio Host Mods: copia os nossos plugins para BepInEx/plugins a cada abertura\n"
       '            Utilities.extractZipFromAssets(appContext, "PrestigioMods.zip", new File(bepInExDir, "plugins"));')

# 5) arquivos dentro do app: plugins + avisos de licenca
assets = os.path.join(app, "src", "main", "assets")
os.makedirs(os.path.join(assets, "legal"), exist_ok=True)
shutil.copyfile(plug_zip, os.path.join(assets, "PrestigioMods.zip"))
shutil.copyfile(os.path.join(fusion, "LICENSE"), os.path.join(assets, "legal", "LICENSE-FusionCore-GPLv3.txt"))
shutil.copyfile(os.path.join(aqui, "AVISO-PRESTIGIO.txt"), os.path.join(assets, "legal", "AVISO-PRESTIGIO.txt"))

# 6) tela inicial propria (troca a lista generica de jogos pela tela do Prestigio)
shutil.copyfile(os.path.join(aqui, "layout", "activity_prestigio_home.xml"),
                 os.path.join(res, "layout", "activity_prestigio_home.xml"))
shutil.copyfile(os.path.join(aqui, "java_patch", "PrestigioHomeActivity.java"),
                 os.path.join(java, "PrestigioHomeActivity.java"))

strings_principal = os.path.join(res, "values", "strings.xml")
extra = ler(os.path.join(aqui, "values", "strings_prestigio.xml"))
extra_linhas = extra.split("\n")[2:-2]   # tira <?xml...?> e <resources>...</resources>
trocar(strings_principal, "</resources>", "\n".join(extra_linhas) + "\n</resources>")

estilos = os.path.join(res, "values", "styles.xml")
trecho_estilos = ler(os.path.join(aqui, "values", "styles.xml.append"))
trocar(estilos, "</resources>", trecho_estilos + "</resources>")

# AndroidManifest: a SelectorActivity original deixa de ser a tela inicial,
# e a PrestigioHomeActivity passa a ser. Troca exata (sem regex) no bloco conhecido.
manifest = os.path.join(app, "src", "main", "AndroidManifest.xml")
bloco_selector_com_launcher = '''    <activity
        android:name="dev.allofus.fusioncore.SelectorActivity"
        android:theme="@style/Theme.Material3.Dark.NoActionBar" android:exported="true"
        android:configChanges="mcc|mnc|locale|touchscreen|keyboard|keyboardHidden|navigation|orientation|screenLayout|uiMode|screenSize|smallestScreenSize|fontScale|layoutDirection|density"
        >
      <intent-filter>
        <category android:name="android.intent.category.LAUNCHER" />
        <action android:name="android.intent.action.MAIN" />
      </intent-filter>
    </activity>'''
bloco_selector_sem_launcher = '''    <activity
        android:name="dev.allofus.fusioncore.SelectorActivity"
        android:theme="@style/Theme.Material3.Dark.NoActionBar" android:exported="false"
        android:configChanges="mcc|mnc|locale|touchscreen|keyboard|keyboardHidden|navigation|orientation|screenLayout|uiMode|screenSize|smallestScreenSize|fontScale|layoutDirection|density"
        >
    </activity>
    <activity
        android:name="dev.allofus.fusioncore.PrestigioHomeActivity"
        android:theme="@style/Theme.Material3.Dark.NoActionBar"
        android:exported="true">
        <intent-filter>
            <action android:name="android.intent.action.MAIN" />
            <category android:name="android.intent.category.LAUNCHER" />
        </intent-filter>
    </activity>'''
trocar(manifest, bloco_selector_com_launcher, bloco_selector_sem_launcher)

print("OK: mudancas do Prestigio aplicadas (versionCode=%s)." % run)
