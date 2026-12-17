using System.Runtime.Versioning;
using System.Security.Cryptography;
using BenchBoot.Aplicacao.Autenticacao;

namespace BenchBoot.Infraestrutura.Autenticacao;

/// <summary>
/// Guarda a sessão num arquivo cifrado para o usuário atual. Arquivo que não abre (outro
/// usuário, outra máquina, corrompido) vira "sem sessão" e o técnico entra de novo.
/// </summary>
public sealed class CofreProtegido(string arquivo, IProtecaoDeDados protecao) : ICofreDeCredenciais
{
    /// <summary>Cofre padrão: %LOCALAPPDATA%\BenchBoot\sessao.bin, protegido pelo DPAPI.</summary>
    [SupportedOSPlatform("windows")]
    public static CofreProtegido DoUsuario() => new(
        Path.Join(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BenchBoot", "sessao.bin"),
        new ProtecaoDoWindows());

    public SessaoDoGitHub? Ler()
    {
        if (!File.Exists(arquivo))
        {
            return null;
        }

        byte[] conteudo;
        try
        {
            conteudo = protecao.Abrir(File.ReadAllBytes(arquivo));
        }
        catch (CryptographicException)
        {
            return null;
        }

        try
        {
            return SerializacaoDaSessao.DeBytes(conteudo);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(conteudo);
        }
    }

    public void Salvar(SessaoDoGitHub sessao)
    {
        var conteudo = SerializacaoDaSessao.ParaBytes(sessao);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(arquivo))!);
            var temporario = arquivo + ".novo";
            File.WriteAllBytes(temporario, protecao.Proteger(conteudo));
            File.Move(temporario, arquivo, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(conteudo);
        }
    }

    public void Apagar() => File.Delete(arquivo);
}
