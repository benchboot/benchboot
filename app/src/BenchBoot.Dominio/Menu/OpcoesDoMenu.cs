namespace BenchBoot.Dominio.Menu;

/// <summary>Ajustes do menu de boot.</summary>
/// <param name="TempoEmSegundos">Contagem até abrir a ISO padrão; 0 desliga.</param>
/// <param name="ArquivoPadrao">ISO que abre sozinha; nulo = a de <see cref="MenuDoVentoy.Padrao"/>.</param>
public sealed record OpcoesDoMenu(int TempoEmSegundos = 15, string? ArquivoPadrao = null);
