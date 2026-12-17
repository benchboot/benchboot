namespace BenchBoot.Infraestrutura.Autenticacao;

/// <summary>Cifra os bytes de forma que só o mesmo usuário, na mesma máquina, consiga abrir.</summary>
public interface IProtecaoDeDados
{
    byte[] Proteger(byte[] dados);

    /// <summary>Lança <see cref="System.Security.Cryptography.CryptographicException"/> se não der para abrir.</summary>
    byte[] Abrir(byte[] protegidos);
}
