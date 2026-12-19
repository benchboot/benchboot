using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>Um pendrive como aparece nas telas inicial e de escolha.</summary>
/// <param name="Estado">Nulo quando o pendrive não tem letra ou não pôde ser lido.</param>
/// <param name="VersaoPublicada">Versão dos Releases, para dizer se há atualização.</param>
public sealed record PendriveNaLista(Disco Disco, EstadoDoPendrive? Estado, string? VersaoPublicada)
{
    public string Letra => Disco.Letra is { } letra ? $"{letra}:" : Textos.SemLetra;

    public string Titulo => $"{Letra} {Disco.Modelo} · {Formatar.Tamanho(Disco.Capacidade)}";

    public bool TemBenchBoot => Estado?.Registro is not null;

    /// <summary>Pode ser atualizado sem apagar: tem Ventoy e a unidade foi lida.</summary>
    public bool PodeAtualizar => Estado is { TemVentoy: true, RegistroDanificado: false } && Disco.Letra is not null;

    public bool AtualizacaoDisponivel =>
        TemBenchBoot && VersaoPublicada is not null && Estado!.Registro!.Versao != VersaoPublicada;

    /// <summary>Já tem a versão publicada: não há o que atualizar.</summary>
    public bool EmDia => TemBenchBoot && VersaoPublicada is not null && !AtualizacaoDisponivel;

    public string Detalhe => Estado switch
    {
        null => Textos.ConteudoIlegivel,
        { Registro: { } registro } => Textos.DetalheBenchBoot(registro.Versao, Formatar.Tamanho(Estado.EspacoLivre)),
        { TemVentoy: true } => Textos.DetalheVentoy(Formatar.Tamanho(Estado.EspacoLivre)),
        _ => Textos.DetalheSemVentoy(Formatar.Tamanho(Estado.EspacoLivre)),
    };

    public string Selo => this switch
    {
        { AtualizacaoDisponivel: true } => Textos.SeloAtualizacao(VersaoPublicada),
        { TemBenchBoot: true } => Textos.SeloEmDia,
        { Estado.RegistroDanificado: true } => Textos.SeloRegistroDanificado,
        _ => Textos.SeloNovo,
    };
}
