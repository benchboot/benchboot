using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>Um pendrive como aparece nas telas inicial e de escolha.</summary>
/// <param name="Estado">Nulo quando o pendrive não tem letra ou não pôde ser lido.</param>
/// <param name="VersaoPublicada">Versão dos Releases, para dizer se há atualização.</param>
public sealed record PendriveNaLista(Disco Disco, EstadoDoPendrive? Estado, string? VersaoPublicada)
{
    public string Letra => Disco.Letra is { } letra ? $"{letra}:" : "Sem letra";

    public string Titulo => $"{Letra} {Disco.Modelo} · {Formatar.Tamanho(Disco.Capacidade)}";

    public bool TemBenchBoot => Estado?.Registro is not null;

    /// <summary>Pode ser atualizado sem apagar: tem Ventoy e a unidade foi lida.</summary>
    public bool PodeAtualizar => Estado is { TemVentoy: true, RegistroDanificado: false } && Disco.Letra is not null;

    public bool AtualizacaoDisponivel =>
        TemBenchBoot && VersaoPublicada is not null && Estado!.Registro!.Versao != VersaoPublicada;

    public string Detalhe => Estado switch
    {
        null => "Não foi possível ler o conteúdo",
        { Registro: { } registro } => $"Ventoy · BenchBoot {registro.Versao} · {Formatar.Tamanho(Estado.EspacoLivre)} livres",
        { TemVentoy: true } => $"Ventoy · {Formatar.Tamanho(Estado.EspacoLivre)} livres",
        _ => $"Sem Ventoy · {Formatar.Tamanho(Estado.EspacoLivre)} livres",
    };

    public string Selo => this switch
    {
        { AtualizacaoDisponivel: true } => $"Atualização disponível: {VersaoPublicada}",
        { TemBenchBoot: true } => "Em dia",
        { Estado.RegistroDanificado: true } => "Registro danificado",
        _ => "Pendrive novo",
    };
}
