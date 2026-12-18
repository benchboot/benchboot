using BenchBoot.Aplicacao.Discos;
using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Aplicacao.Montagem;

/// <summary>O que a tela final mostra.</summary>
/// <param name="NoMenu">As ISOs na ordem do menu de boot.</param>
public sealed record ResumoDaMontagem(
    char Letra,
    string Versao,
    IReadOnlyList<IsoDoCatalogo> NoMenu,
    Tamanho Total,
    TimeSpan Duracao,
    bool VentoyInstalado,
    OpcoesDoVentoy Ventoy);
