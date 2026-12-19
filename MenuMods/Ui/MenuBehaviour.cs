using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using MenuMods.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MenuMods.Ui;

/// <summary>
/// Componente mínimo que o Unity chama todo frame. Toda a lógica fica em PainelPrestigio
/// (classe comum), para não depender de recursos delicados de classes injetadas no jogo.
/// </summary>
public class PrestigioMenuUI : MonoBehaviour
{
    public PrestigioMenuUI(IntPtr ptr) : base(ptr) { }

    public void Update() { PainelPrestigio.AoAtualizar(); }

    public void OnGUI() { PainelPrestigio.AoDesenhar(); }
}

/// <summary>
/// Desenha: logo no menu inicial, logo + botão Social (perfis) no lobby e o botão "Mods" (só para o HOST).
/// Cada parte é protegida: se uma falhar, as outras continuam e o último erro aparece na tela.
/// </summary>
internal static class PainelPrestigio
{
    private static bool _aberto;           // painel de mods
    private static bool _perfilAberto;     // painel de perfis
    private static bool _estavaNoLobby;
    private static bool _imagensCarregadas;

    private static string _cena = "";
    private static bool _noLobby;
    private static bool _souHost;

    private static int _frameDoTick = -1;
    private static int _chamadasUpdate;
    private static int _chamadasGui;
    private static string _ultimoErro = "";
    private static readonly HashSet<string> _errosLogados = new();

    private static float V(ConfigEntry<float> e, float padrao) => e != null ? e.Value : padrao;
    private static bool VB(ConfigEntry<bool> e, bool padrao) => e != null ? e.Value : padrao;

    private static void Erro(string onde, Exception ex)
    {
        _ultimoErro = onde + ": " + ex.GetType().Name + " - " + ex.Message;
        if (_errosLogados.Add(onde))
            Plugin.Logger.LogError("[" + onde + "] " + ex.GetType().Name + ": " + ex.Message);
    }

    // ---------- leituras do jogo (isoladas para não derrubar o resto) ----------

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool LerNoLobby() => LobbyBehaviour.Instance != null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool LerSouHost()
    {
        var c = AmongUsClient.Instance;
        return c != null && c.AmHost;
    }

    // ---------- chamados pelo Unity ----------

    public static void AoAtualizar()
    {
        _chamadasUpdate++;
        if (_chamadasUpdate == 1) Plugin.Logger.LogInfo("Update da interface esta rodando.");
        Tick();
    }

    public static void AoDesenhar()
    {
        _chamadasGui++;
        if (_chamadasGui == 1) Plugin.Logger.LogInfo("OnGUI da interface esta rodando.");
        try
        {
            Tick();
            Desenhar();
        }
        catch (Exception e) { Erro("OnGUI", e); }
    }

    /// <summary>Lógica que roda uma vez por frame (chamada pelo Update e também pelo OnGUI).</summary>
    private static void Tick()
    {
        int frame = Time.frameCount;
        if (frame == _frameDoTick) return;
        _frameDoTick = frame;

        try
        {
            string cena = SceneManager.GetActiveScene().name;
            if (cena != _cena)
            {
                _cena = cena;
                Plugin.Logger.LogInfo("Cena atual: " + cena);
            }
        }
        catch (Exception e) { Erro("Cena", e); }

        try { _noLobby = LerNoLobby(); } catch (Exception e) { _noLobby = false; Erro("Lobby", e); }
        try { _souHost = _noLobby && LerSouHost(); } catch (Exception e) { _souHost = false; Erro("Host", e); }

        try { AcaoExpulsar.Processar(); } catch (Exception e) { Erro("Expulsar", e); }
        try { AvisoSala.Processar(_noLobby, _souHost); } catch (Exception e) { Erro("Aviso", e); }

        try
        {
            if (_noLobby && !_estavaNoLobby) GerenciadorPrestigio.AplicarTodos();   // novo lobby: reaplica as escolhas
            if (!_noLobby) { _aberto = false; _perfilAberto = false; }
            _estavaNoLobby = _noLobby;
        }
        catch (Exception e) { Erro("Aplicar", e); }
    }

    // ---------- desenho ----------

    private static void Desenhar()
    {
        if (!_imagensCarregadas)
        {
            _imagensCarregadas = true;
            try { Imagens.Carregar(); } catch (Exception e) { Erro("Imagens", e); }
        }

        bool menuInicial = _cena.IndexOf("menu", StringComparison.OrdinalIgnoreCase) >= 0;

        // Escala para telas diferentes
        float s = Mathf.Max(0.75f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        float larguraTela = Screen.width / s;
        float alturaTela = Screen.height / s;

        GUI.skin.button.fontSize = 22;
        GUI.skin.box.fontSize = 20;
        GUI.skin.toggle.fontSize = 20;
        GUI.skin.label.fontSize = 15;
        GUI.skin.label.wordWrap = true;

        if (VB(Posicoes.MostrarSelo, true)) DesenharSelo(alturaTela);

        if (menuInicial)
        {
            try { DesenharLogo(larguraTela, V(Posicoes.LogoMenuLargura, 520f), V(Posicoes.LogoMenuY, 8f)); }
            catch (Exception e) { Erro("MenuInicial", e); }
        }
        else if (_noLobby)
        {
            try { DesenharLobby(larguraTela); }
            catch (Exception e) { Erro("Lobby-UI", e); }
        }
    }

    private static string Marca(Texture2D t) => t != null ? "ok" : "falhou";

    private static void DesenharSelo(float alturaTela)
    {
        string txt = "Prestigio Host Mods v" + Plugin.Versao + " (build " + Plugin.Build + ")" +
                     " | cena: " + _cena +
                     " | lobby: " + (_noLobby ? "sim" : "nao") +
                     " | host: " + (_souHost ? "sim" : "nao") +
                     " | upd=" + _chamadasUpdate + " gui=" + _chamadasGui +
                     " | imagens: logo=" + Marca(Imagens.Logo) + " social=" + Marca(Imagens.Social) + " mods=" + Marca(Imagens.BotaoMods) +
                     (Plugin.AvisoCopias.Length > 0 ? " | ATENCAO: copias duplicadas do mod (veja o log)" : "");
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.Label(new Rect(10f, alturaTela - 56f, 1700f, 24f), txt);

        if (_ultimoErro.Length > 0)
        {
            string e = _ultimoErro.Length > 170 ? _ultimoErro.Substring(0, 170) : _ultimoErro;
            GUI.color = new Color(1f, 0.45f, 0.45f, 1f);
            GUI.Label(new Rect(10f, alturaTela - 30f, 1700f, 24f), "ERRO " + e);
        }
        GUI.color = Color.white;
    }

    /// <summary>Desenha uma imagem. Retorna false se não deu (para usar o plano B em texto).</summary>
    private static bool Imagem(Texture2D tex, Rect r)
    {
        if (tex == null) return false;
        try
        {
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            return true;
        }
        catch (Exception e) { Erro("DrawTexture", e); return false; }
    }

    /// <summary>Botão invisível por cima de uma imagem.</summary>
    private static bool CliqueInvisivel(Rect r)
    {
        try { return GUI.Button(r, "", GUIStyle.none); }
        catch (Exception e) { Erro("GUIStyle", e); return GUI.Button(r, ""); }
    }

    private static void DesenharLogo(float larguraTela, float largura, float y)
    {
        var tex = Imagens.Logo;
        if (tex != null)
        {
            float h = largura * tex.height / tex.width;
            var r = new Rect((larguraTela - largura) / 2f, y, largura, h);
            if (Imagem(tex, r)) return;
        }
        // plano B: texto
        GUI.Label(new Rect((larguraTela - largura) / 2f, y, largura, 30f), "PRESTIGIO HOST MODS");
    }

    private static void DesenharLobby(float larguraTela)
    {
        // Logo pequena no topo, no centro
        try { DesenharLogo(larguraTela, V(Posicoes.LogoLobbyLargura, 240f), V(Posicoes.LogoLobbyY, 4f)); }
        catch (Exception e) { Erro("LogoLobby", e); }

        // Botão Social (todos que têm o mod veem)
        float tamanho = V(Posicoes.SocialTamanho, 64f);
        float xSocial = larguraTela - tamanho - V(Posicoes.SocialDistanciaDireita, 24f);
        float ySocial = V(Posicoes.SocialY, 150f);
        try
        {
            var rSocial = new Rect(xSocial, ySocial, tamanho, tamanho);
            bool clicou = Imagem(Imagens.Social, rSocial) ? CliqueInvisivel(rSocial) : GUI.Button(rSocial, "Social");
            if (clicou) _perfilAberto = !_perfilAberto;
        }
        catch (Exception e) { Erro("BotaoSocial", e); }

        if (_perfilAberto)
        {
            try { DesenharPerfis(larguraTela, ySocial + tamanho + 10f); }
            catch (Exception e) { Erro("Perfis", e); }
        }

        if (_souHost)
        {
            try { DesenharPainelMods(); }
            catch (Exception e) { Erro("PainelMods", e); }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DesenharPerfis(float larguraTela, float yInicio)
    {
        var gd = GameData.Instance;
        int n = (gd != null && gd.AllPlayers != null) ? gd.AllPlayers.Count : 0;

        var painel = new Rect(larguraTela - 520f, yInicio, 500f, 80f + Mathf.Max(1, n) * 52f);
        GUI.Box(painel, "Perfis do lobby");

        float y = painel.y + 44f;
        if (gd == null || gd.AllPlayers == null) return;

        for (int i = 0; i < n; i++)
        {
            var p = gd.AllPlayers[i];
            if (p == null || p.Disconnected) continue;

            // Quadradinho com a cor do jogador
            Color cor = Color.gray;
            try
            {
                int idx = p.DefaultOutfit.ColorId;
                if (idx >= 0 && idx < Palette.PlayerColors.Length) cor = Palette.PlayerColors[idx];
            }
            catch { }

            var rCor = new Rect(painel.x + 14f, y + 4f, 30f, 30f);
            GUI.color = cor;
            GUI.DrawTexture(rCor, Texture2D.whiteTexture);
            GUI.color = Color.white;

            string nome = string.IsNullOrEmpty(p.PlayerName) ? "?" : p.PlayerName;
            bool euMesmo = PlayerControl.LocalPlayer != null && p.PlayerId == PlayerControl.LocalPlayer.PlayerId;
            if (euMesmo) nome += " (você)";

            // Nível da conta do Among Us (o jogo compartilha isso com todos na sala)
            string nivel = "Nv. ?";
            try { nivel = "Nv. " + (p.PlayerLevel + 1); } catch { }

            GUI.Label(new Rect(painel.x + 54f, y + 6f, 240f, 30f), nome);
            GUI.Label(new Rect(painel.x + 300f, y + 6f, 90f, 30f), nivel);
            GUI.Label(new Rect(painel.x + 395f, y + 6f, 95f, 30f), "sem id");   // ID/tag do mod vêm na próxima etapa

            y += 46f;
        }
    }

    private static void DesenharPainelMods()
    {
        // Botão MODS (imagem nova; se a imagem falhar, vira um botão de texto)
        float bx = V(Posicoes.ModsX, 20f);
        float by = V(Posicoes.ModsY, 14f);
        float bl = V(Posicoes.ModsLargura, 190f);
        var tex = Imagens.BotaoMods;
        float ba = tex != null ? bl * tex.height / tex.width : 44f;
        var rBotao = new Rect(bx, by, bl, ba);

        bool clicou = Imagem(tex, rBotao) ? CliqueInvisivel(rBotao) : GUI.Button(rBotao, _aberto ? "Fechar" : "Mods");
        if (clicou) _aberto = !_aberto;

        if (!_aberto) return;

        int n = GerenciadorPrestigio.Mods.Count;
        const float linha = 96f;
        var painel = new Rect(bx, by + ba + 10f, 520f, 62f + n * linha);
        GUI.Box(painel, "Prestigio Host Mods (só o host vê)");

        float y = painel.y + 44f;
        foreach (var mod in GerenciadorPrestigio.Mods)
        {
            bool disponivel = mod.Disponivel;
            GUI.enabled = disponivel;

            var icone = Imagens.Icone(mod.Icone);
            float xTexto = painel.x + 14f;
            if (icone != null && Imagem(icone, new Rect(painel.x + 14f, y, 80f, 80f)))
                xTexto = painel.x + 106f;
            float larguraTexto = painel.xMax - xTexto - 14f;

            bool atual = GerenciadorPrestigio.EstaLigado(mod);
            bool novo = GUI.Toggle(new Rect(xTexto, y, larguraTexto, 30f), atual, "  " + mod.Nome);
            if (novo != atual) GerenciadorPrestigio.Mudar(mod, novo);

            string texto = mod.Descricao + "  (por " + mod.Autor + ")";
            if (!disponivel) texto = "DLL deste mod não foi encontrada na pasta plugins.";
            GUI.Label(new Rect(xTexto, y + 32f, larguraTexto, 52f), texto);

            y += linha;
        }

        GUI.enabled = true;
    }
}
