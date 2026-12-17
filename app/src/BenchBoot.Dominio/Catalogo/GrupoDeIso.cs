namespace BenchBoot.Dominio.Catalogo;

/// <summary>Grupos da tela de conteúdo.</summary>
public enum GrupoDeIso
{
    /// <summary>WinPE e Linux de diagnóstico (Release <c>vX.Y.Z</c>).</summary>
    BenchBoot,

    /// <summary>Ferramentas de terceiros espelhadas (Release <c>isos-vX.Y.Z</c>).</summary>
    Terceiros,

    /// <summary>Windows baixado direto da Microsoft.</summary>
    WindowsOficial,
}
