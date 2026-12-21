using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Dominio.Discos;

/// <summary>Regra de ouro: o app só grava num pendrive USB escolhido e confirmado pelo técnico.</summary>
public static class RegrasDoDisco
{
    /// <summary>
    /// Pendrive vendido como "8 GB" tem 8 bilhões de bytes ou menos (cerca de 7,2 a 7,8 GiB depois da
    /// formatação de fábrica). O mínimo em GiB fica abaixo disso para não recusar os pendrives de 8 GB reais.
    /// </summary>
    public static readonly Tamanho CapacidadeMinima = Tamanho.DeMiB(7 * 1024);

    /// <summary>
    /// Muitos pendrives rápidos se anunciam ao Windows como disco fixo, não como mídia removível. USB "fixo"
    /// só é aceito até este tamanho; acima disso parece HD/SSD externo com dados.
    /// </summary>
    public static readonly Tamanho CapacidadeMaximaSeNaoRemovivel = Tamanho.DeGiB(256);

    public static Resultado PodeSerUsado(Disco disco)
    {
        if (disco.EhDiscoDoSistema)
        {
            return Resultado.Falhou("disco.do-sistema", Textos.DiscoDoSistema);
        }

        if (disco.Barramento != Barramento.Usb)
        {
            return Resultado.Falhou("disco.nao-usb", Textos.DiscoNaoUsb);
        }

        if (!disco.EhRemovivel && disco.Capacidade > CapacidadeMaximaSeNaoRemovivel)
        {
            return Resultado.Falhou("disco.nao-removivel", Textos.DiscoNaoRemovivel);
        }

        if (disco.Capacidade < CapacidadeMinima)
        {
            return Resultado.Falhou("disco.pequeno-demais", Textos.DiscoPequenoDemais);
        }

        return Resultado.Sucedeu();
    }

    public static IReadOnlyList<Disco> FiltrarPendrives(IEnumerable<Disco> discos) =>
        [.. discos.Where(d => PodeSerUsado(d).Sucesso)];

    /// <summary>O técnico confirma digitando só a letra da unidade que será apagada.</summary>
    public static bool ConfirmacaoConfere(Disco disco, string digitado)
    {
        var texto = digitado.Trim();
        return disco.Letra is { } letra
            && texto.Length == 1
            && char.ToUpperInvariant(texto[0]) == char.ToUpperInvariant(letra);
    }
}
