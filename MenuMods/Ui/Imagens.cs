using System;
using System.IO;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace MenuMods.Ui;

/// <summary>Carrega as imagens que ficam embutidas dentro da DLL.</summary>
internal static class Imagens
{
    public static Texture2D Logo;
    public static Texture2D Social;

    public static void Carregar()
    {
        Logo = Ler("phm_logo.png");
        Social = Ler("social_logo.png");
        Plugin.Logger.LogInfo("Imagens carregadas: logo=" + (Logo != null) + ", social=" + (Social != null));
    }

    private static Texture2D Ler(string nome)
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string recurso = null;
            foreach (var n in asm.GetManifestResourceNames())
            {
                if (n.EndsWith(nome, StringComparison.OrdinalIgnoreCase)) { recurso = n; break; }
            }
            if (recurso == null)
            {
                Plugin.Logger.LogWarning("Imagem não encontrada dentro da DLL: " + nome);
                return null;
            }

            using var fluxo = asm.GetManifestResourceStream(recurso);
            using var memoria = new MemoryStream();
            fluxo.CopyTo(memoria);

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool ok = ImageConversion.LoadImage(tex, new Il2CppStructArray<byte>(memoria.ToArray()));
            if (!ok)
            {
                Plugin.Logger.LogWarning("Não consegui ler a imagem: " + nome);
                return null;
            }

            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;   // não some ao trocar de tela
            UnityEngine.Object.DontDestroyOnLoad(tex);
            return tex;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Erro ao carregar imagem " + nome + ": " + e.Message);
            return null;
        }
    }
}
