namespace BenchBoot.Dominio.Versoes;

/// <summary>Os três tipos de Release do repositório (ver CONTRIBUTING.md).</summary>
public enum FamiliaDeRelease
{
    /// <summary>Tag <c>vX.Y.Z</c>: WinPE e Linux de diagnóstico.</summary>
    SistemaLive,

    /// <summary>Tag <c>isos-vX.Y.Z</c>: ISOs de terceiros espelhadas.</summary>
    IsosDeTerceiros,

    /// <summary>Tag <c>app-vX.Y.Z</c>: o próprio app.</summary>
    App,
}
