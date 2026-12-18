namespace MenuMods.Core;

/// <summary>Um mod que aparece na lista do menu.</summary>
public interface IMod
{
    string Id { get; }
    string Nome { get; }
    string Descricao { get; }
    string Autor { get; }

    /// <summary>true se o mod foi encontrado (DLL instalada).</summary>
    bool Disponivel { get; }

    void Definir(bool ligado);
}
