using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace MenuMods.Ui;

/// <summary>
/// Carrega as imagens embutidas na DLL. Tenta primeiro o formato de pixels (.phmimg);
/// se falhar, tenta o PNG. O resultado de cada uma aparece no texto do canto da tela.
/// </summary>
internal static class Imagens
{
    public static Texture2D Logo;
    public static Texture2D Social;
    public static Texture2D BotaoMods;
    public static Texture2D IconeDoe;
    public static Texture2D IconeMeta;
    public static Texture2D IconeAlienigena;
    public static Texture2D IconeVerity;
    public static Texture2D RedondoGrande;
    public static Texture2D RedondoPequeno;

    public static string EstadoLogo = "?";
    public static string EstadoSocial = "?";
    public static string EstadoMods = "?";
    public static string EstadoIcone = "?";
    public static string EstadoRedondo = "?";
    public static string Detalhes = "";

    public static Texture2D Icone(string nome)
    {
        if (nome == "doe") return IconeDoe;
        if (nome == "meta") return IconeMeta;
        if (nome == "alienigena") return IconeAlienigena;
        if (nome == "verity") return IconeVerity;
        return null;
    }

    public static void Carregar()
    {
        Logo = Montar("phm_logo", out EstadoLogo);
        Social = Montar("social_logo", out EstadoSocial);
        BotaoMods = Montar("mods_button", out EstadoMods);
        IconeDoe = Montar("icone_doe", out EstadoIcone);
        string eMeta;
        IconeMeta = Montar("icone_meta", out eMeta);
        string eAlien;
        IconeAlienigena = Montar("icone_alienigena", out eAlien);
        string eVerity;
        IconeVerity = Montar("icone_verity", out eVerity);
        string e1, e2;
        RedondoGrande = Montar("round_big", out e1);
        RedondoPequeno = Montar("round_small", out e2);
        EstadoRedondo = (e1 == "falhou" || e2 == "falhou") ? "falhou" : "ok";
        Plugin.Logger.LogInfo("Imagens: logo=" + EstadoLogo + ", social=" + EstadoSocial + ", botaoMods=" + EstadoMods + ", icone=" + EstadoIcone);
    }

    private static Texture2D Montar(string baseNome, out string estado)
    {
        string erro = "";

        try
        {
            var t = LerPixels(baseNome + ".phmimg");
            if (t != null) { estado = "ok"; return t; }
            erro += "pixels: nao achei o recurso; ";
        }
        catch (Exception e)
        {
            erro += "pixels: " + e.GetType().Name + " " + e.Message + "; ";
        }

        try
        {
            var t = LerPng(baseNome + ".png");
            if (t != null) { estado = "ok(png)"; return t; }
            erro += "png: falhou; ";
        }
        catch (Exception e)
        {
            erro += "png: " + e.GetType().Name + " " + e.Message + "; ";
        }

        estado = "falhou";
        Detalhes += baseNome + " -> " + erro;
        Plugin.Logger.LogError("Imagem " + baseNome + " falhou: " + erro);
        return null;
    }

    private static byte[] LerRecurso(string nome)
    {
        var asm = Assembly.GetExecutingAssembly();
        string recurso = null;
        foreach (var n in asm.GetManifestResourceNames())
        {
            if (n.EndsWith(nome, StringComparison.OrdinalIgnoreCase)) { recurso = n; break; }
        }
        if (recurso == null) return null;

        using var fluxo = asm.GetManifestResourceStream(recurso);
        using var memoria = new MemoryStream();
        fluxo.CopyTo(memoria);
        return memoria.ToArray();
    }

    private static Texture2D LerPixels(string nome)
    {
        var comprimido = LerRecurso(nome);
        if (comprimido == null) return null;

        byte[] dados;
        using (var origem = new MemoryStream(comprimido))
        using (var gz = new GZipStream(origem, CompressionMode.Decompress))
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
        return Finalizar(tex);
    }

    private static Texture2D LerPng(string nome)
    {
        var bytes = LerRecurso(nome);
        if (bytes == null) return null;

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        bool ok = ImageConversion.LoadImage(tex, new Il2CppStructArray<byte>(bytes));
        if (!ok || tex.width <= 4) return null;
        return Finalizar(tex);
    }

    private static Texture2D Finalizar(Texture2D tex)
    {
        tex.filterMode = FilterMode.Bilinear;
        try { tex.wrapMode = TextureWrapMode.Clamp; } catch { }
        tex.hideFlags = HideFlags.HideAndDontSave;   // não some ao trocar de tela
        UnityEngine.Object.DontDestroyOnLoad(tex);
        return tex;
    }
}
