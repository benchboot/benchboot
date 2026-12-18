namespace BenchBoot.Aplicacao.Montagem;

/// <summary>As etapas da tela de montagem, na ordem em que acontecem.</summary>
public enum EtapaDaMontagem
{
    Ventoy,
    Isos,
    Menu,
}

public enum SituacaoDoArquivo
{
    NaFila,

    /// <summary>Baixando ou conferindo o SHA-256 (do cache ou do download).</summary>
    Obtendo,

    Copiando,

    /// <summary>Já estava no pendrive com o mesmo SHA-256.</summary>
    Mantido,

    Copiado,

    Removido,

    Falhou,
}

/// <summary>Uma notícia da montagem para a tela.</summary>
/// <param name="Arquivo">A ISO de que a notícia fala, se for sobre uma.</param>
/// <param name="Feito">Bytes (ou porcentagem, na etapa do Ventoy) já feitos.</param>
/// <param name="Linha">Linha para o registro na tela; nula quando é só progresso.</param>
public sealed record AvisoDeProgresso(
    EtapaDaMontagem Etapa,
    string? Arquivo = null,
    SituacaoDoArquivo? Situacao = null,
    long Feito = 0,
    long Total = 0,
    string? Linha = null);
