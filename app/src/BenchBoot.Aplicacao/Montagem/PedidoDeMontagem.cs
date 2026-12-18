using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;
using BenchBoot.Dominio.Menu;

namespace BenchBoot.Aplicacao.Montagem;

public enum ModoDeMontagem
{
    /// <summary>Apaga o pendrive, instala o Ventoy e copia tudo.</summary>
    DoZero,

    /// <summary>Mantém o Ventoy e as ISOs iguais; troca só o que mudou.</summary>
    Atualizar,
}

/// <summary>Tudo o que o técnico escolheu nas telas do pendrive e do conteúdo.</summary>
/// <param name="Confirmacao">A letra digitada para apagar o pendrive (só no modo do zero).</param>
public sealed record PedidoDeMontagem(
    Disco Pendrive,
    ModoDeMontagem Modo,
    string Confirmacao,
    OpcoesDoVentoy Ventoy,
    CatalogoCarregado Catalogo,
    IReadOnlyList<IsoDoCatalogo> Selecionadas,
    OpcoesDoMenu Menu);
