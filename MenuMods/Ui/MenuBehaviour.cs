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

        try { AvisoSala.Processar(_noLobby, _souHost); } catch (Exception e) { LogarUmaVez("Aviso", e); }

        try
        {
            if (_noLobby && !_estavaNoLobby) GerenciadorPrestigio.AplicarTodos();   // novo lobby: reaplica as escolhas
            if (!_noLobby) { _aberto = false; _perfilAberto = false; }
            _estavaNoLobby = _noLobby;
        }
        catch (Exception e) { LogarUmaVez("Aplicar", e); }
    }

    private static void DesenharImagemCentralizada(Texture2D tex, float larguraTela, float largura, float y)
    {
        if (tex == null) return;
        float altura = largura * tex.height / tex.width;
        GUI.DrawTexture(new Rect((larguraTela - largura) / 2f, y, largura, altura), tex, ScaleMode.ScaleToFit, true);
    }

    public void OnGUI()
    {
        try
        {
            if (!_imagensCarregadas) { _imagensCarregadas = true; Imagens.Carregar(); }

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

            if (Posicoes.MostrarSelo.Value) DesenharSelo(alturaTela);

            if (menuInicial) DesenharMenuInicial(larguraTela);
            else if (_noLobby) DesenharLobby(larguraTela);
        }
        catch (Exception e) { LogarUmaVez("OnGUI", e); }
    }

    private static string Marca(Texture2D t) => t != null ? "ok" : "falhou";

    private void DesenharSelo(float alturaTela)
    {
        string txt = "Prestigio Host Mods v" + Plugin.Versao + " (build " + Plugin.Build + ")" +
                     " | cena: " + _cena +
                     " | lobby: " + (_noLobby ? "sim" : "nao") +
                     " | host: " + (_souHost ? "sim" : "nao") +
                     " | imagens: logo=" + Marca(Imagens.Logo) + " social=" + Marca(Imagens.Social) + " mods=" + Marca(Imagens.BotaoMods) +
                     (Plugin.AvisoCopias.Length > 0 ? " | ATENCAO: copias duplicadas do mod (veja o log)" : "");
        GUI.color = new Color(1f, 1f, 1f, 0.8f);
        GUI.Label(new Rect(10f, alturaTela - 30f, 1500f, 24f), txt);
        GUI.color = Color.white;
    }

    private void DesenharMenuInicial(float larguraTela)
    {
        // Logo grande, no topo e no centro do menu inicial
        DesenharImagemCentralizada(Imagens.Logo, larguraTela, Posicoes.LogoMenuLargura.Value, Posicoes.LogoMenuY.Value);
    }

    private void DesenharLobby(float larguraTela)
    {
        // Logo pequena no topo, no centro
        try { DesenharImagemCentralizada(Imagens.Logo, larguraTela, Posicoes.LogoLobbyLargura.Value, Posicoes.LogoLobbyY.Value); }
        catch (Exception e) { LogarUmaVez("LogoLobby", e); }

        // Botão Social (todos que têm o mod veem)
        float tamanho = Posicoes.SocialTamanho.Value;
        float xSocial = larguraTela - tamanho - Posicoes.SocialDistanciaDireita.Value;
        float ySocial = Posicoes.SocialY.Value;
        try
        {
            var rSocial = new Rect(xSocial, ySocial, tamanho, tamanho);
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
            try { DesenharPerfis(larguraTela, ySocial + tamanho + 10f); }
            catch (Exception e) { LogarUmaVez("Perfis", e); }
        }

        if (_souHost)
        {
            try { DesenharPainelMods(); }
            catch (Exception e) { LogarUmaVez("PainelMods", e); }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void DesenharPerfis(float larguraTela, float yInicio)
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

    private void DesenharPainelMods()
    {
        // Botão MODS (imagem nova)
        float bx = Posicoes.ModsX.Value;
        float by = Posicoes.ModsY.Value;
        float bl = Posicoes.ModsLargura.Value;
        var tex = Imagens.BotaoMods;
        float ba = tex != null ? bl * tex.height / tex.width : 44f;
        var rBotao = new Rect(bx, by, bl, ba);

        if (tex != null)
        {
            GUI.DrawTexture(rBotao, tex, ScaleMode.ScaleToFit, true);
            if (GUI.Button(rBotao, "", GUIStyle.none)) _aberto = !_aberto;
        }
        else
        {
            if (GUI.Button(rBotao, _aberto ? "Fechar" : "Mods")) _aberto = !_aberto;
        }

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
            if (icone != null)
            {
                GUI.DrawTexture(new Rect(painel.x + 14f, y, 80f, 80f), icone, ScaleMode.ScaleToFit, true);
                xTexto = painel.x + 106f;
            }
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
