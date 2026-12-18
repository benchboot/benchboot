using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Aplicacao.Downloads;

/// <summary>Pasta local onde as ISOs baixadas ficam para os próximos pendrives.</summary>
public interface ICacheDeIsos
{
    /// <summary>Pasta do cache, para mostrar ao técnico.</summary>
    string Pasta { get; }

    /// <summary>Quanto as ISOs prontas ocupam no cache.</summary>
    Tamanho Ocupado();

    /// <summary>Caminho da ISO pronta (hash conferido).</summary>
    string CaminhoFinal(IsoDoCatalogo iso);

    /// <summary>Caminho do download em andamento; nunca vai para o pendrive.</summary>
    string CaminhoParcial(IsoDoCatalogo iso);

    bool Existe(string caminho);

    /// <summary>Move o download conferido para o caminho final, substituindo o que houver.</summary>
    void Promover(string parcial, string final);

    void Apagar(string caminho);
}
