using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MenuMods.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MenuMods.Ui;

/// <summary>
/// Desenha: logo no menu inicial, logo + botão Social (perfis) no lobby,
/// e o botão "Mods" (só para o HOST). Cada parte é protegida: se uma falhar,
/// as outras continuam e o erro vai para o log (BepInEx/LogOutput.log).
/// </summary>
public class PrestigioMenuUI : MonoBehaviour
{
    public PrestigioMenuUI(IntPtr ptr) : base(ptr) { }

    // ===== AJUSTES DE POSIÇÃO (medidas em uma tela virtual de 1080 de altura) =====
    private const float LogoMenuLargura = 420f;    // logo grande do menu inicial
    private const float LogoLobbyLargura = 230f;   // logo pequena do lobby
    private const float SocialTamanho = 58f;       // botão social
    // ==============================================================================

    private bool _aberto;          // painel de mods
    private bool _perfilAberto;    // painel de perfis
    private bool _estavaNoLobby;
    private bool _imagensCarregadas;

    private string _cena = "";
    private bool _noLobby;
    private bool _souHost;

    private readonly HashSet<string> _errosJaLogados = new();

    private void LogarUmaVez(string onde, Exception e)
    {
        if (!_errosJaLogados.Add(onde)) return;
        Plugin.Logger.LogError("[" + onde + "] " + e.GetType().Name + ": " + e.Message);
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

    public void Update()
    {
        try { AcaoExpulsar.Processar(); } catch (Exception e) { LogarUmaVez("Expulsar", e); }

        try
        {
            string cena = SceneManager.GetActiveScene().name;
            if (cena != _cena)
            {
                _cena = cena;
                Plugin.Logger.LogInfo("Cena atual: " + cena);
            }
        }
        catch (Exception e) { LogarUmaVez("Cena", e); }

        try { _noLobby = LerNoLobby(); } catch (Exception e) { _noLobby = false; LogarUmaVez("Lobby", e); }
        try { _souHost = _noLobby && LerSouHost(); } catch (Exception e) { _souHost = false; LogarUmaVez("Host", e); }

        try
        {
            if (_noLobby && !_estavaNoLobby) GerenciadorPrestigio.AplicarTodos();   // novo lobby: reaplica as escolhas
            if (!_noLobby) { _aberto = false; _perfilAberto = false; }
            _estavaNoLobby = _noLobby;
        }
        catch (Exception e) { LogarUmaVez("Aplicar", e); }
    }

    private static void DesenharImagem(Texture2D tex, float x, float y, float largura)
    {
        if (tex == null) return;
        float altura = largura * tex.height / tex.width;
        GUI.DrawTexture(new Rect(x, y, largura, altura), tex, ScaleMode.ScaleToFit, true);
    }

    public void OnGUI()
    {
        try
        {
            if (!_imagensCarregadas) { _imagensCarregadas = true; Imagens.Carregar(); }

            bool menuInicial = _cena == "MainMenu";
            if (!menuInicial && !_noLobby) return;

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

            if (menuInicial) DesenharMenuInicial(larguraTela, alturaTela);
            else DesenharLobby(larguraTela);
        }
        catch (Exception e) { LogarUmaVez("OnGUI", e); }
    }

    private void DesenharMenuInicial(float larguraTela, float alturaTela)
    {
        // Logo grande, embaixo no centro do menu inicial
        var tex = Imagens.Logo;
        if (tex == null) return;
        float h = LogoMenuLargura * tex.height / tex.width;
        DesenharImagem(tex, (larguraTela - LogoMenuLargura) / 2f, alturaTela - h - 20f, LogoMenuLargura);
    }

    private void DesenharLobby(float larguraTela)
    {
        // Logo pequena no topo, no centro
        try { DesenharImagem(Imagens.Logo, (larguraTela - LogoLobbyLargura) / 2f, 6f, LogoLobbyLargura); }
        catch (Exception e) { LogarUmaVez("LogoLobby", e); }

        // Botão Social (todos que têm o mod veem)
        try
        {
            float xSocial = _souHost ? 160f : 20f;
            var rSocial = new Rect(xSocial, 14f, SocialTamanho, SocialTamanho);
            if (Imagens.Social != null)
            {
                GUI.DrawTexture(rSocial, Imagens.Social, ScaleMode.ScaleToFit, true);
                if (GUI.Button(rSocial, "", GUIStyle.none)) _perfilAberto = !_perfilAberto;
            }
            else
            {
                if (GUI.Button(rSocial, "Social")) _perfilAberto = !_perfilAberto;
            }
        }
        catch (Exception e) { LogarUmaVez("BotaoSocial", e); }

        if (_perfilAberto)
        {
            try { DesenharPerfis(larguraTela); }
            catch (Exception e) { LogarUmaVez("Perfis", e); }
        }

        if (_souHost)
        {
            try { DesenharPainelMods(); }
            catch (Exception e) { LogarUmaVez("PainelMods", e); }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void DesenharPerfis(float larguraTela)
    {
        var gd = GameData.Instance;
        int n = (gd != null && gd.AllPlayers != null) ? gd.AllPlayers.Count : 0;

        var painel = new Rect(larguraTela - 520f, 84f, 500f, 80f + Mathf.Max(1, n) * 52f);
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

    private void DesenharPainelMods()
    {
        if (GUI.Button(new Rect(20f, 20f, 130f, 44f), _aberto ? "Fechar" : "Mods"))
            _aberto = !_aberto;

        if (!_aberto) return;

        int n = GerenciadorPrestigio.Mods.Count;
        var painel = new Rect(20f, 84f, 480f, 70f + n * 78f);
        GUI.Box(painel, "Prestigio Host Mod (só o host vê)");

        GUILayout.BeginArea(new Rect(painel.x + 14f, painel.y + 38f, painel.width - 28f, painel.height - 46f));

        foreach (var mod in GerenciadorPrestigio.Mods)
        {
            bool disponivel = mod.Disponivel;
            GUI.enabled = disponivel;

            bool atual = GerenciadorPrestigio.EstaLigado(mod);
            bool novo = GUILayout.Toggle(atual, "  " + mod.Nome);
            if (novo != atual) GerenciadorPrestigio.Mudar(mod, novo);

            string linha = mod.Descricao + "  (por " + mod.Autor + ")";
            if (!disponivel) linha = "DLL deste mod não foi encontrada na pasta plugins.";
            GUILayout.Label(linha);
            GUILayout.Space(6f);
        }

        GUI.enabled = true;
        GUILayout.EndArea();
    }
}
