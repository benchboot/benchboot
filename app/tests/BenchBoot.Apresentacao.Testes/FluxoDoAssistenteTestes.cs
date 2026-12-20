using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Aplicacao.Historico;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Telas;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using NSubstitute;

namespace BenchBoot.Apresentacao.Testes;

/// <summary>O caminho feliz e os desvios do assistente, tela a tela.</summary>
public class FluxoDoAssistenteTestes
{
    private readonly Ambiente _ambiente = new();

    private void VentoyInstalaEMontaAUnidade() =>
        _ambiente.Ventoy.InstalarAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            _ambiente.Estado('F', new EstadoDoPendrive(Tamanho.DeGiB(29), TemVentoy: true, null));
            return Resultado.Sucedeu();
        });

    [Fact]
    public async Task Inicio_MostraVersaoPendrivesCacheEAvisos()
    {
        var janela = await _ambiente.JanelaIniciadaAsync();
        var inicio = janela.Inicio;

        janela.TelaAtual.ShouldBe(inicio);
        janela.MostraPassos.ShouldBeFalse();
        janela.TextoDoGitHub.ShouldBe("GitHub: não conectado");
        inicio.VersaoPublicada.ShouldBe("v0.1.0");
        inicio.ItensDaVersao.Select(i => i.Texto).ShouldBe(["BB Diag (Linux): GPU, bateria e fonte", "Ferramentas de terceiros"]);
        inicio.ItensDaVersao[1].Valor.ShouldBe("2 ISOs");
        inicio.Avisos.ShouldHaveSingleItem().ShouldContain("BB Live");
        inicio.Pendrives.Select(p => p.Titulo).ShouldBe(["F: Kingston DataTraveler · 32,0 GB", "E: SanDisk Ultra · 64,0 GB"]);
        inicio.Selecionado!.Disco.ShouldBe(Ambiente.Antigo);
        inicio.TextoDeAtualizar.ShouldBe("Atualizar E: para v0.1.0");
        inicio.TextoDoCache.ShouldBe("2,0 GB já baixados em C:\\BenchBootCache");
        inicio.SemPendrive.ShouldBeFalse();
        inicio.Erro.ShouldBeNull();
        inicio.PrepararNovoCommand.CanExecute(null).ShouldBeTrue();
        inicio.AtualizarPendriveCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task Inicio_PendriveEmDia_NaoOfereceAtualizar()
    {
        _ambiente.Estado('E', new EstadoDoPendrive(Tamanho.DeGiB(40), TemVentoy: true, new Dominio.Montagem.RegistroDoPendrive("v0.1.0", _ambiente.Relogio.Agora, [])));

        var inicio = (await _ambiente.JanelaIniciadaAsync()).Inicio;

        inicio.Selecionado!.Disco.ShouldBe(Ambiente.Antigo);
        inicio.Selecionado.Selo.ShouldBe("Em dia");
        inicio.TextoDeAtualizar.ShouldBe("E: já está em v0.1.0");
        inicio.AtualizarPendriveCommand.CanExecute(null).ShouldBeFalse();
        inicio.PrepararNovoCommand.CanExecute(null).ShouldBeTrue();
    }

    [Fact]
    public async Task Inicio_ComHistorico_MostraAsUltimas()
    {
        _ambiente.Historico.Ler().Returns([
            new MontagemRegistrada(_ambiente.Relogio.Agora, "SanDisk Ultra", 7, "v0.1.0", true),
            new MontagemRegistrada(_ambiente.Relogio.Agora, "Multilaser", 3, "v0.1.0", false),
        ]);

        var inicio = (await _ambiente.JanelaIniciadaAsync()).Inicio;

        inicio.Historico[0].Texto.ShouldEndWith("SanDisk Ultra · 7 ISOs");
        inicio.Historico[0].Valor.ShouldBe("v0.1.0 · OK");
        inicio.Historico[1].Valor.ShouldBe("incompleto");
        inicio.Historico[1].Destaque.ShouldBeTrue();
    }

    [Fact]
    public async Task Inicio_SemReleases_MostraErroENaoDeixaMontar()
    {
        _ambiente.Fonte.ListarAsync("benchboot/benchboot", Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<IReadOnlyList<Aplicacao.Catalogo.ReleasePublicado>>("releases.rede", "Sem conexão com o GitHub."));

        var inicio = (await _ambiente.JanelaIniciadaAsync()).Inicio;

        inicio.Erro.ShouldBe("Sem conexão com o GitHub.");
        inicio.VersaoPublicada.ShouldBe("indisponível");
        inicio.ItensDaVersao.ShouldBeEmpty();
        inicio.PrepararNovoCommand.CanExecute(null).ShouldBeFalse();
        inicio.AtualizarPendriveCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public async Task Inicio_SemPendriveEComErroNosDiscos()
    {
        _ambiente.Lista.ListarAsync(default).ReturnsForAnyArgs(
            Resultado.Falhou<IReadOnlyList<Dominio.Discos.Disco>>("discos.leitura", "WMI falhou."));

        var inicio = (await _ambiente.JanelaIniciadaAsync()).Inicio;

        inicio.SemPendrive.ShouldBeTrue();
        inicio.Erro.ShouldBe("WMI falhou.");
        inicio.Selecionado.ShouldBeNull();
        inicio.TextoDeAtualizar.ShouldBe("Atualizar pendrive");
        inicio.PrepararNovoCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public async Task DoZero_PendriveConteudoMontagemEPronto()
    {
        VentoyInstalaEMontaAUnidade();
        var janela = await _ambiente.JanelaIniciadaAsync();

        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = janela.TelaAtual.ShouldBeOfType<PendriveViewModel>();
        janela.Passo.ShouldBe(1);
        pendrive.Selecionado!.Disco.ShouldBe(Ambiente.Novo);
        pendrive.TituloDoAviso.ShouldBe("Tudo em F: será apagado");
        pendrive.TextoDoAviso.ShouldContain("pendrive F:");
        pendrive.TextoDoBotao.ShouldBe("Digite F para avançar");
        pendrive.AvancarCommand.CanExecute(null).ShouldBeFalse();
        pendrive.Mbr = true;
        pendrive.Gpt.ShouldBeFalse();
        pendrive.Mbr = false;
        pendrive.Confirmacao = "f";
        pendrive.TextoDoBotao.ShouldBe("Avançar");
        pendrive.AvancarCommand.Execute(null);

        var conteudo = janela.TelaAtual.ShouldBeOfType<ConteudoViewModel>();
        janela.Passo.ShouldBe(2);
        conteudo.BenchBoot.Select(i => i.Nome).ShouldBe(["BB Diag (Linux): GPU, bateria e fonte"]);
        conteudo.Terceiros.Select(i => i.Nome).ShouldBe(["GParted Live", "Memtest86+"]);
        conteudo.Terceiros[0].Descricao.ShouldBe("GPL-2.0 · partições");
        conteudo.Terceiros[0].Tamanho.ShouldBe("0,6 GB");
        conteudo.Subtitulo.ShouldContain("v0.1.0");
        conteudo.TituloDoEspaco.ShouldBe("Espaço no pendrive F:");
        conteudo.TextoDoBotao.ShouldBe("Montar pendrive");
        conteudo.EspacoUsado.ShouldBe("2,1 GB");
        conteudo.JaNoCache.ShouldBe("1,4 GB");
        conteudo.BaixarAgora.ShouldBe("0,7 GB");
        conteudo.Selecionadas.ShouldBe("3 ISOs selecionadas");
        conteudo.Cabe.ShouldBeTrue();
        conteudo.TextoDaSobra.ShouldStartWith("Sobram");
        conteudo.Avisos.ShouldHaveSingleItem();

        conteudo.Terceiros[1].Marcada = false;
        conteudo.Selecionadas.ShouldBe("2 ISOs selecionadas");
        conteudo.MontarCommand.Execute(null);

        var pronto = janela.TelaAtual.ShouldBeOfType<ProntoViewModel>();
        janela.Passo.ShouldBe(4);
        await _ambiente.Ventoy.Received(1).InstalarAsync(Ambiente.Novo, new Aplicacao.Discos.OpcoesDoVentoy(true, true), Arg.Any<IProgress<int>?>());
        pronto.Titulo.ShouldBe("Pendrive F: pronto");
        pronto.Subtitulo.ShouldStartWith("BenchBoot v0.1.0 · 2 ISOs · 2,0 GB · montado em");
        pronto.Menu.ShouldBe(["1. BB Diag (Linux): GPU, bateria e fonte · abre sozinho em 15 s", "2. GParted Live"]);
        pronto.Verificacao.Select(v => v.Valor).ShouldBe(["2 de 2", "instalado · GPT", "Ativado", "F:\\benchboot.json"]);
        pronto.Total.ShouldBe(Tamanho.DeMiB(2000));
        _ambiente.Historico.Received(1).Adicionar(Arg.Is<MontagemRegistrada>(m => m.Concluida && m.Isos == 2));
    }

    [Fact]
    public async Task DoZero_MbrSemSecureBoot_AparecemNoResumo()
    {
        VentoyInstalaEMontaAUnidade();
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = (PendriveViewModel)janela.TelaAtual;
        pendrive.Gpt = false;
        pendrive.SecureBoot = false;
        pendrive.Confirmacao = "F";
        pendrive.AvancarCommand.Execute(null);

        ((ConteudoViewModel)janela.TelaAtual).MontarCommand.Execute(null);

        var pronto = janela.TelaAtual.ShouldBeOfType<ProntoViewModel>();
        pronto.Verificacao.Select(v => v.Valor).ShouldBe(["3 de 3", "instalado · MBR", "Desativado", "F:\\benchboot.json"]);
    }

    [Fact]
    public async Task Pendrive_TrocarDeEscolha_LimpaAConfirmacaoEVoltaAoInicio()
    {
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = (PendriveViewModel)janela.TelaAtual;
        pendrive.Confirmacao = "F";

        pendrive.Selecionado = pendrive.Pendrives[1];

        pendrive.Confirmacao.ShouldBeEmpty();
        pendrive.TextoDoBotao.ShouldBe("Digite E para avançar");
        pendrive.VoltarCommand.Execute(null);
        janela.TelaAtual.ShouldBe(janela.Inicio);
        janela.Passo.ShouldBe(0);
    }

    [Fact]
    public async Task Conteudo_VoltarNoDoZero_VoltaParaOPendrive()
    {
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = (PendriveViewModel)janela.TelaAtual;
        pendrive.Confirmacao = "F";
        pendrive.AvancarCommand.Execute(null);

        ((ConteudoViewModel)janela.TelaAtual).VoltarCommand.Execute(null);

        janela.TelaAtual.ShouldBeOfType<PendriveViewModel>();
    }

    [Fact]
    public async Task Conteudo_NadaMarcadoOuSemEspaco_NaoDeixaMontar()
    {
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = (PendriveViewModel)janela.TelaAtual;
        pendrive.Confirmacao = "F";
        pendrive.AvancarCommand.Execute(null);
        var conteudo = (ConteudoViewModel)janela.TelaAtual;

        foreach (var iso in conteudo.BenchBoot.Concat(conteudo.Terceiros))
        {
            iso.Marcada = false;
        }

        conteudo.Selecionadas.ShouldBe("0 ISOs selecionadas");
        conteudo.MontarCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public async Task Atualizar_VaiDiretoAoConteudoECopiaSoONovo()
    {
        var janela = await _ambiente.JanelaIniciadaAsync();

        janela.Inicio.AtualizarPendriveCommand.Execute(null);
        var conteudo = janela.TelaAtual.ShouldBeOfType<ConteudoViewModel>();
        conteudo.TextoDoBotao.ShouldBe("Atualizar E:");
        conteudo.MontarCommand.Execute(null);

        janela.TelaAtual.ShouldBeOfType<ProntoViewModel>().Verificacao[1].Valor.ShouldBe("mantido");
        await _ambiente.Ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task Atualizar_VoltarVaiParaOInicio()
    {
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.AtualizarPendriveCommand.Execute(null);

        ((ConteudoViewModel)janela.TelaAtual).VoltarCommand.Execute(null);

        janela.TelaAtual.ShouldBe(janela.Inicio);
    }

    [Fact]
    public async Task Atualizar_QueNaoCabe_MostraQuantoFalta()
    {
        _ambiente.Estado('E', new EstadoDoPendrive(Tamanho.DeMiB(100), TemVentoy: true, null));
        var janela = await _ambiente.JanelaIniciadaAsync();

        janela.Inicio.AtualizarPendriveCommand.Execute(null);

        var conteudo = (ConteudoViewModel)janela.TelaAtual;
        conteudo.Cabe.ShouldBeFalse();
        conteudo.FracaoUsada.ShouldBe(1);
        conteudo.TextoDaSobra.ShouldStartWith("Faltam");
        conteudo.MontarCommand.CanExecute(null).ShouldBeFalse();
    }

    [Fact]
    public async Task Pronto_EjetarEMontarOutro()
    {
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.AtualizarPendriveCommand.Execute(null);
        ((ConteudoViewModel)janela.TelaAtual).MontarCommand.Execute(null);
        var pronto = (ProntoViewModel)janela.TelaAtual;

        pronto.EjetarCommand.Execute(null);
        pronto.MensagemDeEjecao.ShouldBe("Pode tirar o pendrive.");
        _ambiente.Ejetor.Ejetar('E').Returns(Resultado.Falhou("ejetar.ocupado", "O pendrive está em uso."));
        pronto.EjetarCommand.Execute(null);
        pronto.MensagemDeEjecao.ShouldBe("O pendrive está em uso.");
        pronto.AbrirRegistroCommand.Execute(null);
        _ambiente.Registro.Received(1).Abrir();

        pronto.MontarOutroCommand.Execute(null);
        janela.TelaAtual.ShouldBe(janela.Inicio);
    }

    [Fact]
    public async Task Montagem_FalhaMostraOErroEVoltaAoInicio()
    {
        _ambiente.Hash.Sha256Async(default!, default).ReturnsForAnyArgs(new string('b', 64));
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.AtualizarPendriveCommand.Execute(null);

        ((ConteudoViewModel)janela.TelaAtual).MontarCommand.Execute(null);

        var montagem = janela.TelaAtual.ShouldBeOfType<MontagemViewModel>();
        montagem.Titulo.ShouldBe("Montando o pendrive E:");
        montagem.Terminou.ShouldBeTrue();
        montagem.Erro!.ShouldContain("chegou diferente do publicado");
        montagem.Rodando.ShouldBeFalse();
        montagem.Arquivos.ShouldContain(a => a.Estado == EstadoNaTela.Falhou && a.Situacao == "Falhou");
        montagem.Etapas.ShouldContain(e => e.Estado == EstadoNaTela.Falhou);
        montagem.Registro.ShouldContain(l => l.Contains("chegou diferente", StringComparison.Ordinal));
        _ambiente.Historico.Received(1).Adicionar(Arg.Is<MontagemRegistrada>(m => !m.Concluida));
        montagem.AbrirRegistroCommand.Execute(null);
        _ambiente.Registro.Received(1).Abrir();

        montagem.VoltarCommand.Execute(null);
        janela.TelaAtual.ShouldBe(janela.Inicio);
    }

    [Fact]
    public async Task Montagem_VentoyChegaA100EFalha_EtapaFicaComoFalhou()
    {
        _ambiente.Ventoy.InstalarAsync(default!, default!, default).ReturnsForAnyArgs(c =>
        {
            c.Arg<IProgress<int>?>()!.Report(100);
            return Task.FromResult(Resultado.Falhou("ventoy.falhou", "O Ventoy não conseguiu gravar o pendrive."));
        });
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = (PendriveViewModel)janela.TelaAtual;
        pendrive.Confirmacao = "F";
        pendrive.AvancarCommand.Execute(null);
        ((ConteudoViewModel)janela.TelaAtual).MontarCommand.Execute(null);

        var montagem = janela.TelaAtual.ShouldBeOfType<MontagemViewModel>();
        montagem.Erro!.ShouldStartWith("O Ventoy não conseguiu gravar");
        montagem.Etapas[0].Estado.ShouldBe(EstadoNaTela.Falhou);
        montagem.Etapas[0].Situacao.ShouldBe("Interrompido");
        montagem.TextoDoAndamento.ShouldBe("0% concluído");
    }

    [Fact]
    public async Task Montagem_AcompanhaVentoyArquivosEEtapas()
    {
        var porta = new TaskCompletionSource<Resultado>();
        _ambiente.Ventoy.InstalarAsync(default!, default!, default).ReturnsForAnyArgs(c =>
        {
            c.Arg<IProgress<int>?>()!.Report(40);
            return porta.Task;
        });
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = (PendriveViewModel)janela.TelaAtual;
        pendrive.Confirmacao = "F";
        pendrive.AvancarCommand.Execute(null);
        ((ConteudoViewModel)janela.TelaAtual).MontarCommand.Execute(null);

        var montagem = janela.TelaAtual.ShouldBeOfType<MontagemViewModel>();
        montagem.Rodando.ShouldBeTrue();
        montagem.Etapas.Count.ShouldBe(3);
        montagem.Etapas[0].Nome.ShouldBe("Instalar o Ventoy no F:");
        montagem.Etapas[0].Situacao.ShouldBe("40%");
        montagem.Etapas[0].Estado.ShouldBe(EstadoNaTela.EmAndamento);
        montagem.Arquivos.Select(a => a.Tamanho).ShouldBe(["1,4 GB", "0,6 GB", "100 MB"]);
        montagem.TextoDoAndamento.ShouldBe("0% concluído");

        montagem.CancelarCommand.Execute(null);
        _ambiente.Estado('F', new EstadoDoPendrive(Tamanho.DeGiB(29), TemVentoy: true, null));
        porta.SetResult(Resultado.Sucedeu());
        await Task.Yield();

        montagem.Terminou.ShouldBeTrue();
        montagem.Erro!.ShouldStartWith("Montagem cancelada");
        montagem.Etapas[0].Estado.ShouldBe(EstadoNaTela.Concluido);
    }

    [Fact]
    public async Task Montagem_ProgressoDeCadaArquivo()
    {
        VentoyInstalaEMontaAUnidade();
        MontagemViewModel? vista = null;
        _ambiente.Arquivos.CopiarAsync(default!, default, default!, default, default).ReturnsForAnyArgs(c =>
        {
            c.Arg<IProgress<long>?>()!.Report(c.ArgAt<string>(2) == "memtest.iso" ? 50L * 1024 * 1024 : 0);
            if (c.ArgAt<string>(2) == "memtest.iso")
            {
                var arquivo = vista!.Arquivos.Single(a => a.Nome == "memtest.iso");
                arquivo.Situacao.ShouldBe("Hash OK · copiando 50%");
                arquivo.Fracao.ShouldBe(0.75);
                vista.Etapas[1].Situacao.ShouldBe("2 de 3");
            }

            return Resultado.Sucedeu();
        });
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(JanelaViewModel.TelaAtual) && janela.TelaAtual is MontagemViewModel m)
            {
                vista = m;
            }
        };
        janela.Inicio.PrepararNovoCommand.Execute(null);
        var pendrive = (PendriveViewModel)janela.TelaAtual;
        pendrive.Confirmacao = "F";
        pendrive.AvancarCommand.Execute(null);

        ((ConteudoViewModel)janela.TelaAtual).MontarCommand.Execute(null);

        janela.TelaAtual.ShouldBeOfType<ProntoViewModel>();
        vista!.Fracao.ShouldBe(1, 0.0001);
        vista.TextoDoAndamento.ShouldBe("100% concluído");
        vista.Arquivos.ShouldAllBe(a => a.Estado == EstadoNaTela.Concluido);
        vista.Etapas.ShouldAllBe(e => e.Estado == EstadoNaTela.Concluido && e.Situacao == "Concluído");
        _ambiente.Registro.Received().Escrever(Arg.Is<string>(l => l.Contains("Pendrive pronto.", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Montagem_AtualizarComIsoMantida_MostraJaEstava()
    {
        _ambiente.Estado('E', new EstadoDoPendrive(Tamanho.DeGiB(40), TemVentoy: true, new Dominio.Montagem.RegistroDoPendrive("v0.0.9", _ambiente.Relogio.Agora, [
            new Dominio.Montagem.ArquivoGerenciado("memtest.iso", Tamanho.DeMiB(100), Ambiente.HashA),
        ])));
        MontagemViewModel? vista = null;
        var janela = await _ambiente.JanelaIniciadaAsync();
        janela.PropertyChanged += (_, _) => vista ??= janela.TelaAtual as MontagemViewModel;
        janela.Inicio.AtualizarPendriveCommand.Execute(null);

        ((ConteudoViewModel)janela.TelaAtual).MontarCommand.Execute(null);

        vista!.Etapas.Count.ShouldBe(2);
        vista.Arquivos.Single(a => a.Nome == "memtest.iso").Situacao.ShouldBe("Já estava no pendrive");
    }
}
