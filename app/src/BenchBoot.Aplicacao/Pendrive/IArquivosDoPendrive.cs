using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Montagem;

namespace BenchBoot.Aplicacao.Gravacao;

/// <summary>Como o pendrive está agora.</summary>
/// <param name="TemVentoy">A unidade é a partição de dados do Ventoy.</param>
/// <param name="Registro">O benchboot.json, se o pendrive já foi montado pelo app.</param>
/// <param name="RegistroDanificado">Existe um benchboot.json, mas ele não pôde ser lido.</param>
public sealed record EstadoDoPendrive(
    Tamanho EspacoLivre, bool TemVentoy, RegistroDoPendrive? Registro, bool RegistroDanificado = false);

/// <summary>Arquivos na unidade do pendrive (pela letra). Nunca sai da raiz da unidade.</summary>
public interface IArquivosDoPendrive
{
    Task<Resultado<EstadoDoPendrive>> LerAsync(char letra, CancellationToken cancelamento);

    /// <summary>Copia uma ISO para a raiz. O arquivo só aparece com o nome final quando a cópia termina.</summary>
    /// <param name="progresso">Bytes já copiados.</param>
    Task<Resultado> CopiarAsync(
        string origem, char letra, string arquivo, IProgress<long>? progresso, CancellationToken cancelamento);

    /// <summary>Apaga uma ISO da raiz. Arquivo que já não existe não é erro.</summary>
    Resultado Apagar(char letra, string arquivo);

    /// <summary>Grava o menu (<c>ventoy/ventoy.json</c>) ou o registro (<c>benchboot.json</c>).</summary>
    Resultado GravarTexto(char letra, string caminho, string conteudo);

    /// <summary>Grava o tema BenchBoot do menu em <c>ventoy/benchboot</c>. Não mexe em outros temas.</summary>
    Resultado GravarTema(char letra);

    Resultado CriarPasta(char letra, string pasta);
}
