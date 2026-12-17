using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Dominio.Menu;

/// <summary>Uma ISO no menu de boot. <paramref name="ClasseDoTema"/> escolhe o ícone (ex.: windows, debian).</summary>
public sealed record ItemDoMenu(IsoDoCatalogo Iso, string? ClasseDoTema = null);
