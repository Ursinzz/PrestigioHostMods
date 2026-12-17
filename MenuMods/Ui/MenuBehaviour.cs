using System;
using MenuMods.Core;
using UnityEngine;

namespace MenuMods.Ui;

/// <summary>
/// Desenha o botão "Mods" e a lista de mods. Só aparece para o HOST, dentro do lobby.
/// </summary>
public class PrestigioMenuUI : MonoBehaviour
{
    public PrestigioMenuUI(IntPtr ptr) : base(ptr) { }

    private bool _aberto;
    private bool _estavaNoLobby;

    private static bool NoLobby() => LobbyBehaviour.Instance != null;

    private static bool DeveAparecer()
    {
        var c = AmongUsClient.Instance;
        return c != null && c.AmHost && NoLobby();
    }

    public void Update()
    {
        bool lobby = NoLobby();
        if (lobby && !_estavaNoLobby) GerenciadorPrestigio.AplicarTodos();   // novo lobby: reaplica as escolhas
        if (!lobby) _aberto = false;
        _estavaNoLobby = lobby;
    }

    public void OnGUI()
    {
        if (!DeveAparecer()) return;

        // Escala para telas diferentes
        float s = Mathf.Max(0.75f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));

        GUI.skin.button.fontSize = 22;
        GUI.skin.box.fontSize = 20;
        GUI.skin.toggle.fontSize = 20;
        GUI.skin.label.fontSize = 15;
        GUI.skin.label.wordWrap = true;

        if (GUI.Button(new Rect(20f, 20f, 130f, 44f), _aberto ? "Fechar" : "Mods"))
            _aberto = !_aberto;

        if (!_aberto) return;

        int n = GerenciadorPrestigio.Mods.Count;
        var painel = new Rect(20f, 72f, 480f, 70f + n * 78f);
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
