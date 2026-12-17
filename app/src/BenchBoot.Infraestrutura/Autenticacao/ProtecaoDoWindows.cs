using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace BenchBoot.Infraestrutura.Autenticacao;

/// <summary>
/// DPAPI do Windows no escopo do usuário atual: a mesma proteção que o Gerenciador de
/// Credenciais usa, sem código nativo no app.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProtecaoDoWindows : IProtecaoDeDados
{
    private static readonly byte[] Entropia = Encoding.UTF8.GetBytes("BenchBoot/github");

    public byte[] Proteger(byte[] dados) => ProtectedData.Protect(dados, Entropia, DataProtectionScope.CurrentUser);

    public byte[] Abrir(byte[] protegidos) => ProtectedData.Unprotect(protegidos, Entropia, DataProtectionScope.CurrentUser);
}
