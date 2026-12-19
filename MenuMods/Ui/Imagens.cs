using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace MenuMods.Ui;

/// <summary>
/// Carrega as imagens embutidas na DLL. Elas ficam salvas já como pixels (RGBA) comprimidos,
/// então não dependem de nenhum módulo de leitura de PNG do Unity.
/// </summary>
internal static class Imagens
{
    public static Texture2D Logo;
    public static Texture2D Social;
    public static Texture2D BotaoMods;
    public static Texture2D IconeDoe;

    public static Texture2D Icone(string nome)
    {
        if (nome == "doe") return IconeDoe;
        return null;
    }

    public static void Carregar()
    {
        Logo = Ler("phm_logo.phmimg");
        Social = Ler("social_logo.phmimg");
        BotaoMods = Ler("mods_button.phmimg");
        IconeDoe = Ler("icone_doe.phmimg");
        Plugin.Logger.LogInfo("Imagens carregadas: logo=" + (Logo != null) + ", social=" + (Social != null) + ", botaoMods=" + (BotaoMods != null));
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

            byte[] dados;
            using (var fluxo = asm.GetManifestResourceStream(recurso))
            using (var gz = new GZipStream(fluxo, CompressionMode.Decompress))
            using (var memoria = new MemoryStream())
            {
                gz.CopyTo(memoria);
                dados = memoria.ToArray();
            }

            int largura = BitConverter.ToInt32(dados, 0);
            int altura = BitConverter.ToInt32(dados, 4);
            var pixels = new byte[dados.Length - 8];
            Buffer.BlockCopy(dados, 8, pixels, 0, pixels.Length);

            var tex = new Texture2D(largura, altura, TextureFormat.RGBA32, false);
            tex.LoadRawTextureData(new Il2CppStructArray<byte>(pixels));
            tex.Apply(false, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;   // não some ao trocar de tela
            UnityEngine.Object.DontDestroyOnLoad(tex);
            return tex;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Erro ao carregar imagem " + nome + ": " + e.GetType().Name + ": " + e.Message);
            return null;
        }
    }
}
