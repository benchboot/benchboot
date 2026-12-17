using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Dominio.Discos;

/// <summary>Um disco físico visto pelo Windows, como a Infraestrutura o descreve.</summary>
/// <param name="Numero">Número do disco físico (\\.\PhysicalDriveN).</param>
/// <param name="Letra">Letra da unidade, se houver.</param>
/// <param name="EhDiscoDoSistema">Tem a partição do Windows ou de boot deste PC.</param>
public sealed record Disco(
    int Numero,
    char? Letra,
    string Modelo,
    Tamanho Capacidade,
    Barramento Barramento,
    bool EhRemovivel,
    bool EhDiscoDoSistema);
