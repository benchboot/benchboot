using BenchBoot.Dominio.Comum;

namespace BenchBoot.Apresentacao.Comum;

/// <summary>Roda o que mexe na tela na thread da interface.</summary>
public interface IDespachante
{
    void Executar(Action acao);
}

/// <summary>Abre um endereço no navegador padrão.</summary>
public interface INavegadorExterno
{
    void Abrir(Uri endereco);
}

/// <summary>Ejeta a unidade com segurança.</summary>
public interface IEjetorDeUnidade
{
    Resultado Ejetar(char letra);
}

/// <summary>Registro (log) do app, num arquivo que o técnico pode abrir.</summary>
public interface IRegistroDoApp
{
    void Escrever(string linha);

    void Abrir();
}
