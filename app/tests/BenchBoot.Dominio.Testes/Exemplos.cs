using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Dominio.Testes;

/// <summary>Dados de exemplo usados pelos testes (valores fictícios).</summary>
internal static class Exemplos
{
    public const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    public const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    public static IsoDoCatalogo Iso(string id, long mib, string hash = HashA, GrupoDeIso grupo = GrupoDeIso.Terceiros) =>
        IsoDoCatalogo.Criar(id, $"Nome de {id}", $"{id}.iso", Tamanho.DeMiB(mib), hash, grupo).Valor!;

    public static Disco Pendrive(long gib = 32, char letra = 'F', bool sistema = false,
        Barramento barramento = Barramento.Usb, bool removivel = true) =>
        new(2, letra, "Kingston DataTraveler", Tamanho.DeGiB(gib), barramento, removivel, sistema);
}
