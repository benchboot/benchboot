using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Dominio.Discos;

/// <summary>Regra de ouro: o app só grava num pendrive USB escolhido e confirmado pelo técnico.</summary>
public static class RegrasDoDisco
{
    public static readonly Tamanho CapacidadeMinima = Tamanho.DeGiB(8);

    public static Resultado PodeSerUsado(Disco disco)
    {
        if (disco.EhDiscoDoSistema)
        {
            return Resultado.Falhou("disco.do-sistema", "Este é o disco do Windows deste PC e nunca pode ser usado.");
        }

        if (disco.Barramento != Barramento.Usb)
        {
            return Resultado.Falhou("disco.nao-usb", "Só pendrives USB podem ser usados.");
        }

        if (!disco.EhRemovivel)
        {
            return Resultado.Falhou("disco.nao-removivel", "Este disco USB não é removível (parece um HD externo).");
        }

        if (disco.Capacidade < CapacidadeMinima)
        {
            return Resultado.Falhou("disco.pequeno-demais", "O pendrive precisa ter pelo menos 8 GB.");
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
