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
def trocar(p, antigo, novo):
    s = ler(p)
    if antigo not in s:
        sys.exit("ERRO: nao achei este trecho em %s:\n  %s" % (p, antigo))
    gravar(p, s.replace(antigo, novo, 1))

app = os.path.join(fusion, "fusionApp")
res = os.path.join(app, "src", "main", "res")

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

# 3) icones
for nome in ("ic_launcher_foreground.png", "ic_launcher_background.png", "app_icon.png"):
    shutil.copyfile(os.path.join(aqui, "icone", nome), os.path.join(res, "mipmap-mdpi", nome))

# 4) copiar nossos plugins para a pasta plugins toda vez que o jogo abre
j = os.path.join(app, "src", "main", "java", "dev", "allofus", "fusioncore", "BootstrapActivity.java")
alvo = 'Utilities.extractZipFromAssets(appContext, "BepInEx-arm64.zip", bepInExDir, "config/");'
trocar(j, alvo, alvo + "\n"
       "            // Prestigio Host Mods: copia os nossos plugins para BepInEx/plugins a cada abertura\n"
       '            Utilities.extractZipFromAssets(appContext, "PrestigioMods.zip", new File(bepInExDir, "plugins"));')

# 5) arquivos dentro do app: plugins + avisos de licenca
assets = os.path.join(app, "src", "main", "assets")
os.makedirs(os.path.join(assets, "legal"), exist_ok=True)
shutil.copyfile(plug_zip, os.path.join(assets, "PrestigioMods.zip"))
shutil.copyfile(os.path.join(fusion, "LICENSE"), os.path.join(assets, "legal", "LICENSE-FusionCore-GPLv3.txt"))
shutil.copyfile(os.path.join(aqui, "AVISO-PRESTIGIO.txt"), os.path.join(assets, "legal", "AVISO-PRESTIGIO.txt"))

print("OK: mudancas do Prestigio aplicadas (versionCode=%s)." % run)
