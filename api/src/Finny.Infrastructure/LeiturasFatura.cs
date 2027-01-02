using System.Data;
using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finny.Infrastructure;

public sealed partial class LeiturasFatura(
    BancoFinny banco, TimeProvider relogio, ConfiguracaoPluggy configuracao, ILogger<LeiturasFatura> logger) : ILeiturasFatura
{
    public async Task<LeituraPersistida?> ConsultarAsync(ContaId conta, CancellationToken cancelamento)
    {
        // Todas as consultas leem o mesmo retrato. Ele não bloqueia as gravações, nem espera por elas.
        await using var retrato = await banco.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        await retrato.CommitAsync(cancelamento);
        return leitura;
    }

    internal async Task<LeituraPersistida?> LerAsync(ContaId conta, CancellationToken cancelamento)
    {
        var estado = await banco.Contas.AsNoTracking().SingleOrDefaultAsync(item => item.Id == conta.Valor, cancelamento);
        if (estado is null) return null;

        var ciclos = await banco.Ciclos.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .OrderBy(item => item.Conexao).ThenBy(item => item.Credito).ThenBy(item => item.Mes).ThenBy(item => item.Id).ToListAsync(cancelamento);
        var cobrancas = await banco.Cobrancas.AsNoTracking()
            .Where(item => item.ContaId == conta.Valor && item.Desfecho == null)
            .OrderBy(item => item.Conexao).ThenBy(item => item.Referencia).ToListAsync(cancelamento);
        var faturas = new FaturasDoBanco((await banco.FaturasFechadas.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToListAsync(cancelamento)).Select(item => item.ParaDominio()));
        // Inclui os meses removidos, que não aparecem nas cobranças acima.
        var meses = (await banco.Cobrancas.AsNoTracking().Where(item => item.ContaId == conta.Valor && item.RecorrenciaId != null)
            .Select(item => new { item.RecorrenciaId, item.RecorrenciaMes }).ToListAsync(cancelamento))
            .ToLookup(item => item.RecorrenciaId!.Value, item => item.RecorrenciaMes!);
        var recorrencias = (await banco.Recorrencias.AsNoTracking().Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento))
            .ToDictionary(item => item.Id, item => item.ParaDominio(meses[item.Id]));
        var origens = await banco.Origens.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .OrderBy(item => item.Conexao).ThenBy(item => item.Nome).ThenBy(item => item.Credito).ToListAsync(cancelamento);
        var responsaveis = await banco.Responsaveis.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .OrderBy(item => item.NomeNormalizado).ToListAsync(cancelamento);
        var revisoes = await banco.Atribuicoes.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.LancamentoId, cancelamento);
        var atribuicoes = revisoes.ToDictionary(item => item.Key, item => item.Value.ParaDominio());
        var divisoes = await banco.Divisoes.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.LancamentoId, item => item.ParaDominio(), cancelamento);
        var tipos = await banco.Tipos.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.LancamentoId, item => item.ParaDominio(), cancelamento);
        var vinculos = await banco.Vinculos.AsNoTracking().Where(item => item.ContaId == conta.Valor).ToDictionaryAsync(
            item => new ChaveDoCartao(item.Conexao, item.Credito, item.FinalNormalizado), item => item.ParaDominio(), cancelamento);
        var limites = await banco.Limites.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.ResponsavelId, item => item.ParaDominio(), cancelamento);
        var leitura = new LeituraPersistida(estado.UltimaLeituraUtil, ciclos.Select(item => item.ParaDominio()).ToArray(),
            cobrancas.Select(item => item.ParaDominio() with
                {
                    Classificacao = tipos.GetValueOrDefault(item.Id, ClassificacaoDaCompra.Inicial),
                    OcultaDoTotal = revisoes.GetValueOrDefault(item.Id)?.OcultaDoTotal == true,
                }).ToArray(), origens.Select(item => item.ParaDominio()).ToArray(),
            estado.HouveDadosNaTentativa, estado.UltimaTentativa,
            responsaveis.Select(item => new Responsavel(item.Id, item.Nome)).ToArray(), atribuicoes, divisoes, vinculos)
            { Hoje = PixEOutros.Hoje(relogio), Recorrencias = recorrencias, Faturas = faturas, Conexoes = configuracao.Conexoes, Limites = limites };
        // O mês aberto depende das calculadas que ainda contam, por isso elas saem antes de qualquer outra regra.
        return ComprasSemVencimento.AbrirCartoesConfirmados(ParcelasCalculadas.SemAsVencidas(leitura, faturas, configuracao.Conexoes));
    }

    public async Task<ResultadoDaAtribuicao> ResponderVencimentoAsync(
        QuemEdita quem, Guid compra, EscolhaDoVencimento escolha, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        var item = leitura?.Cobrancas.SingleOrDefault(item => item.Id == compra);
        if (leitura is null || item is null) return ResultadoDaAtribuicao.NaoEncontrada;
        if (Recusar(AlcanceDaEdicao.Conferir(quem, leitura, compra)) is { } fora) return fora;
        // O vencimento pode ter virado, ou o banco pode ter respondido, desde que a tela foi aberta.
        if (ConsultarFaturas.MesAberto(leitura) != escolha.Vencimento ||
            !ComprasSemVencimento.AceitaResposta(leitura, item, escolha.Vencimento))
            return ResultadoDaAtribuicao.Conflito;

        var salva = await banco.Cobrancas.SingleAsync(item => item.ContaId == conta.Valor && item.Id == compra, cancelamento);
        salva.RespostaMes = escolha.DaFatura is null ? null : escolha.Vencimento;
        salva.RespostaDaFatura = escolha.DaFatura ?? false;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return ResultadoDaAtribuicao.Salva;
    }

    public async Task<ResultadoDaAtribuicao> ConfirmarEstornoAsync(QuemEdita quem, Guid sugestao, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is null) return quem.EhAdm ? ResultadoDaAtribuicao.Conflito : ResultadoDaAtribuicao.NaoEncontrada;
        if (Recusar(AlcanceDaEdicao.Conferir(quem, leitura, sugestao)) is { } fora) return fora;
        if (leitura.Cobrancas.Any(item => item is { Manual: true, ForaDoCartao: false } && item.Id == sugestao)) return ResultadoDaAtribuicao.Salva;

        var compra = LancamentosEditaveis.ComprasComSugestao(leitura).SingleOrDefault(bloco => bloco.Itens.Any(item => item.Id == sugestao));
        if (compra is null) return ResultadoDaAtribuicao.Conflito;

        var origem = compra.Itens.Single(item => item.Id == sugestao).Cobranca;
        var manual = await banco.Cobrancas.SingleOrDefaultAsync(item => item.ContaId == conta.Valor && item.Id == sugestao, cancelamento);
        if (manual is null)
        {
            manual = new()
            {
                Id = sugestao, ContaId = conta.Valor, Conexao = origem.Conexao, Referencia = origem.Referencia, Manual = true,
            };
            banco.Cobrancas.Add(manual);
        }
        AtualizarCobranca(manual, origem, identidadePendente: false);
        manual.Mes = origem.Mes;
        manual.MotivoPendente = null;
        manual.Desfecho = null;
        manual.CreditoSubstitutoId = null;
        await AcompanharCompraAsync(conta, leitura, compra, sugestao, cancelamento);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return ResultadoDaAtribuicao.Salva;
    }

    /// <summary>
    /// O estorno confirmado entra na compra como ela está: com a pessoa que a ADM escolheu para os outros estornos e fora do
    /// total, quando ela toda está. Sem essa escolha, ele fica com o dono do cartão, como o estorno que o banco envia. Uma edição que ele guardava de uma confirmação desfeita deixa de valer.
    /// </summary>
    private async Task AcompanharCompraAsync(ContaId conta, LeituraPersistida leitura, EstornosParcelados.Bloco compra,
        Guid estorno, CancellationToken cancelamento)
    {
        var pessoas = compra.Contabilizados.Where(item => item.Cobranca.Natureza == Natureza.Estorno)
            .Select(item => leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial))
            .Select(item => item.Propria ? item.ResponsavelId : (Guid?)null).Distinct().ToArray();
        var estado = pessoas is [{ } pessoa] ? new EstadoDaParcela(pessoa, null, Propria: true)
            : new(leitura.Vinculos.GetValueOrDefault(ChaveDoCartao.De(compra.Itens.Single(item => item.Id == estorno).Cobranca))?.ResponsavelId ?? Responsavel.Voce.Id, null);
        var oculta = compra.Contabilizados.All(item => item.OcultaDoTotal);
        var anterior = await banco.Atribuicoes.AsNoTracking().SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == estorno, cancelamento);
        if (anterior is null && estado == new EstadoDaParcela(Responsavel.Voce.Id, null) && !oculta) return;
        await GravarEstadoAsync(conta, estorno, estado, cancelamento);
        await GravarOcultacaoAsync(conta, estorno, oculta, cancelamento);
    }

    public async Task<ResultadoDaAtribuicao> DesfazerEstornoAsync(QuemEdita quem, Guid ajuste, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var manual = await banco.Cobrancas.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.Id == ajuste && item.Manual && !item.ForaDoCartao, cancelamento);
        if (!quem.EhAdm && (manual is null || await LerAsync(conta, cancelamento) is not { } leitura ||
            !AlcanceDaEdicao.Alcanca(quem, leitura, manual.ParaDominio()))) return ResultadoDaAtribuicao.NaoEncontrada;
        if (manual is null || manual.Desfecho == DesfechoDoAjuste.Substituido) return ResultadoDaAtribuicao.Conflito;

        manual.Desfecho = DesfechoDoAjuste.Desfeito;
        manual.MotivoPendente = null;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return ResultadoDaAtribuicao.Salva;
    }

    public async Task<GravacaoDaAtribuicao> AtribuirAsync(
        QuemEdita quem, Guid lancamento, EscolhaDeResponsavel escolha, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        // Outra gravação da conta só lê a versão depois desta terminar.
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is null) return new(ResultadoDaAtribuicao.NaoEncontrada);
        if (!await ConheceAsync(conta, leitura, lancamento, cancelamento)) return new(ResultadoDaAtribuicao.NaoEncontrada);
        var permissao = AlcanceDaEdicao.Conferir(quem, leitura, lancamento, EdicaoComDesfazer.Atribuicao);
        if (Recusar(permissao) is { } fora) return new(fora);
        if (AtribuirCompra.Resolver(escolha, leitura.Responsaveis) is not { } responsavel)
            return new(ResultadoDaAtribuicao.NaoEncontrada);
        // O comprovante só traz o gasto de volta para a pessoa. Ele não serve para passá-lo a mais alguém.
        if (permissao == Permissao.PorComprovante && (!quem.Alcanca(responsavel.Id) || escolha.Alcance == AlcanceDoGasto.EsteEProximos))
            return new(ResultadoDaAtribuicao.NaoEncontrada);

        var atual = leitura.Atribuicoes.GetValueOrDefault(lancamento, Atribuicao.Inicial);
        if (!AtribuirCompra.PodeEditar(leitura, lancamento) || atual.Versao != escolha.Versao ||
            leitura.Divisoes.ContainsKey(lancamento))
            return new(ResultadoDaAtribuicao.Conflito);
        var repeticao = PixEOutros.Repeticao(leitura, lancamento);
        if (AlcanceDoGasto.Conferir(repeticao, escolha.Alcance) is { } recusa) return new(recusa);
        var proximos = escolha.Alcance == AlcanceDoGasto.EsteEProximos ? new EstadoDaParcela(responsavel.Id, null) : null;
        // Com a repetição parada não há pergunta. Se ela voltar, os próximos ficam como o gasto ficou.
        var alvo = proximos is null ? PixEOutros.RepeticaoParada(leitura, lancamento) : repeticao;
        var criados = alvo is null ? [] : await PosterioresAsync((await GastoAsync(conta, lancamento, cancelamento))!, cancelamento);
        if (alvo is not null && ProximosDeOutraPessoa(quem, permissao, leitura, alvo, criados.Select(item => item.Id)))
            return new(ResultadoDaAtribuicao.ProximosDeOutraPessoa);
        if (atual.ResponsavelId == responsavel.Id && (proximos is null ||
            (proximos == repeticao!.Proximos && criados.All(item => SelecionarLancamentos.Retratar(leitura, item.ParaDominio()).Estado == proximos))))
            return new(ResultadoDaAtribuicao.Salva);

        CadastrarSeForNovo(conta, leitura, responsavel);
        var atribuicao = await AvancarVersaoAsync(conta, lancamento, cancelamento);
        atribuicao.ResponsavelId = ParaBanco(responsavel.Id);
        if (alvo is not null)
        {
            await EditarProximosAsync(conta, lancamento, alvo, new(responsavel.Id, null), atual.ResponsavelId, atribuicao.Versao, cancelamento);
            await EditarJaCriadosAsync(conta, leitura, lancamento, atribuicao.Versao, criados, _ => new(responsavel.Id, null), cancelamento);
        }
        return new(ResultadoDaAtribuicao.Salva, await ConcluirAsync(quem, transacao, cancelamento));
    }

    public async Task<GravacaoDaDivisao> DividirAsync(
        QuemEdita quem, Guid lancamento, EscolhaDeDivisao escolha, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is null || !await ConheceAsync(conta, leitura, lancamento, cancelamento))
            return new(ResultadoDaAtribuicao.NaoEncontrada);
        var permissao = AlcanceDaEdicao.Conferir(quem, leitura, lancamento, EdicaoComDesfazer.FimDaDivisao, EdicaoComDesfazer.Divisao);
        if (Recusar(permissao) is { } fora) return new(fora);
        var partes = DividirLancamento.Partes(escolha);
        // O comprovante só refaz uma divisão em que a pessoa tem parte.
        if (permissao == Permissao.PorComprovante &&
            (!quem.TemParte(new(partes.PrimeiroResponsavelId, partes)) || escolha.Alcance == AlcanceDoGasto.EsteEProximos))
            return new(ResultadoDaAtribuicao.NaoEncontrada);
        var disponiveis = leitura.Responsaveis.Append(Responsavel.Voce).Select(item => item.Id).ToHashSet();
        if (!disponiveis.Contains(partes.PrimeiroResponsavelId) || !disponiveis.Contains(partes.SegundoResponsavelId))
            return new(ResultadoDaAtribuicao.NaoEncontrada);
        if (!DividirLancamento.PodeGravar(leitura, lancamento, escolha.Versao, escolha.ValorDoLancamentoCentavos))
            return new(ResultadoDaAtribuicao.Conflito);
        var repeticao = PixEOutros.Repeticao(leitura, lancamento);
        if (AlcanceDoGasto.Conferir(repeticao, escolha.Alcance) is { } recusa) return new(recusa);
        var comProximos = escolha.Alcance == AlcanceDoGasto.EsteEProximos;
        // Editar uma divisão vale só para o mês da tela.
        if (comProximos && leitura.Divisoes.ContainsKey(lancamento)) return new(ResultadoDaAtribuicao.Conflito);
        var alvo = comProximos ? repeticao : PixEOutros.RepeticaoParada(leitura, lancamento);
        var criados = alvo is null ? [] : await PosterioresAsync((await GastoAsync(conta, lancamento, cancelamento))!, cancelamento);
        if (alvo is not null && ProximosDeOutraPessoa(quem, permissao, leitura, alvo, criados.Select(item => item.Id)))
            return new(ResultadoDaAtribuicao.ProximosDeOutraPessoa);
        if (leitura.Divisoes.GetValueOrDefault(lancamento) == partes)
            return new(ResultadoDaAtribuicao.Salva, escolha.Versao);

        // O responsável da atribuição não muda: é para ele que o valor volta quando a divisão for desfeita.
        var atribuicao = await AvancarVersaoAsync(conta, lancamento, cancelamento);
        await GravarPartesAsync(conta, lancamento, partes, cancelamento);
        if (alvo is not null)
        {
            var dono = leitura.Atribuicoes.GetValueOrDefault(lancamento, Atribuicao.Inicial).ResponsavelId;
            // O dono deste mês pode ter sido escolhido com Só este. Os próximos conservam o deles, salvo com a repetição parada.
            await EditarProximosAsync(conta, lancamento, alvo, new(comProximos ? alvo.Proximos.ResponsavelId : dono, partes), dono, atribuicao.Versao, cancelamento);
            await EditarJaCriadosAsync(conta, leitura, lancamento, atribuicao.Versao, criados,
                estado => new(comProximos ? estado.ResponsavelId : dono, partes), cancelamento);
        }
        return new(ResultadoDaAtribuicao.Salva, atribuicao.Versao, ComProximos: comProximos,
            Marcas: await ConcluirAsync(quem, transacao, cancelamento));
    }

    public async Task<GravacaoDaDivisao> DesfazerDivisaoAsync(
        QuemEdita quem, Guid lancamento, DesfazimentoDaDivisao pedido, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is null || !await ConheceAsync(conta, leitura, lancamento, cancelamento))
            return new(ResultadoDaAtribuicao.NaoEncontrada);
        var permissao = AlcanceDaEdicao.Conferir(quem, leitura, lancamento, EdicaoComDesfazer.Divisao);
        if (Recusar(permissao) is { } fora) return new(fora);
        if (!leitura.Divisoes.ContainsKey(lancamento) ||
            !DividirLancamento.PodeGravar(leitura, lancamento, pedido.Versao, pedido.ValorDoLancamentoCentavos))
            return new(ResultadoDaAtribuicao.Conflito);

        var repeticao = PixEOutros.Repeticao(leitura, lancamento);
        var alvo = repeticao ?? PixEOutros.RepeticaoParada(leitura, lancamento);
        IReadOnlySet<Guid> juntos = alvo is null ? new HashSet<Guid>() : await EditadosComOsProximosAsync(conta, leitura, alvo, cancelamento);
        var proximos = repeticao is not null
            ? await ProximosAntesDaDivisaoAsync(conta, lancamento, repeticao, pedido.Versao, juntos.Contains(lancamento), cancelamento)
            : alvo is not null ? new(leitura.Atribuicoes.GetValueOrDefault(lancamento, Atribuicao.Inicial).ResponsavelId, null) : null;
        var criados = proximos is null ? [] : await DestinosDosJaCriadosAsync(conta, leitura, lancamento, pedido.Versao, alvo!, proximos,
            repeticao is null || juntos.Contains(lancamento) ? juntos : new HashSet<Guid>(), cancelamento);
        if (proximos is not null && ProximosDeOutraPessoa(quem, permissao, leitura, alvo!, criados.Keys))
            return new(ResultadoDaAtribuicao.ProximosDeOutraPessoa);

        var divididas = await DivididasJuntoAsync(conta, leitura, lancamento, pedido.Versao, cancelamento);
        foreach (var id in divididas.Append(lancamento))
        {
            var dono = leitura.Atribuicoes.GetValueOrDefault(id, Atribuicao.Inicial).ResponsavelId;
            await GravarEstadoAsync(conta, id, new(dono, null), cancelamento);
        }
        if (proximos is not null)
        {
            GravarProximos(await RecorrenciaAsync(conta, alvo!.Id, cancelamento), proximos);
            await DevolverJaCriadosAsync(conta, criados, cancelamento);
        }
        return new(ResultadoDaAtribuicao.Salva, pedido.Versao + 1, divididas.Length + 1, repeticao is not null && proximos is not null,
            await ConcluirAsync(quem, transacao, cancelamento));
    }

    /// <summary>
    /// O que os próximos meses recebem sem a divisão que têm em comum com o gasto: o que valia antes de Este e os próximos ou,
    /// se o gasto já nasceu dividido ou foi dividido junto com eles em um mês anterior, o dono deles. Nulo quando a divisão é só do gasto: uma edição só dele avança a versão
    /// e desfaz essa ligação, como nas parcelas.
    /// </summary>
    private async Task<EstadoDaParcela?> ProximosAntesDaDivisaoAsync(
        ContaId conta, Guid gasto, Recorrencia repeticao, int versao, bool divididoJunto, CancellationToken cancelamento)
    {
        var edicao = await banco.EdicoesDeRecorrencia.AsNoTracking().SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == gasto && item.VersaoConfirmada == versao, cancelamento);
        return edicao?.ProximosAnteriores() ?? (versao == PixEOutros.VersaoDoCadastro || divididoJunto ? repeticao.Proximos with { Divisao = null } : null);
    }

    /// <summary>Muda o que os próximos meses recebem e guarda o estado anterior para o aviso desfazer.</summary>
    private async Task EditarProximosAsync(ContaId conta, Guid gasto, Recorrencia repeticao, EstadoDaParcela proximos,
        Guid responsavelAnterior, int versao, CancellationToken cancelamento)
    {
        GravarProximos(await RecorrenciaAsync(conta, repeticao.Id, cancelamento), proximos);
        var edicao = await banco.EdicoesDeRecorrencia.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == gasto, cancelamento);
        if (edicao is null)
        {
            edicao = new() { ContaId = conta.Valor, LancamentoId = gasto };
            banco.EdicoesDeRecorrencia.Add(edicao);
        }
        var (dono, divisao, _) = repeticao.Proximos;
        edicao.VersaoConfirmada = versao;
        edicao.ResponsavelAnteriorId = ParaBanco(responsavelAnterior);
        edicao.ProximosResponsavelId = ParaBanco(dono);
        edicao.ProximosPrimeiroId = divisao is null ? null : ParaBanco(divisao.PrimeiroResponsavelId);
        edicao.ProximosSegundoId = divisao is null ? null : ParaBanco(divisao.SegundoResponsavelId);
        edicao.ProximosPrimeiraParte = divisao?.PrimeiraParteCentavos;
        edicao.ProximosSegundaParte = divisao?.SegundaParteCentavos;
    }

    private Task<RecorrenciaPersistida> RecorrenciaAsync(ContaId conta, Guid id, CancellationToken cancelamento) =>
        banco.Recorrencias.SingleAsync(item => item.ContaId == conta.Valor && item.Id == id, cancelamento);

    private static void GravarProximos(RecorrenciaPersistida recorrencia, EstadoDaParcela proximos)
    {
        recorrencia.VersaoDosProximos++;
        var (dono, divisao, _) = proximos;
        recorrencia.ResponsavelId = ParaBanco(dono);
        recorrencia.PrimeiroResponsavelId = divisao is null ? null : ParaBanco(divisao.PrimeiroResponsavelId);
        recorrencia.SegundoResponsavelId = divisao is null ? null : ParaBanco(divisao.SegundoResponsavelId);
        recorrencia.PrimeiraParteCentavos = divisao?.PrimeiraParteCentavos;
        recorrencia.SegundaParteCentavos = divisao?.SegundaParteCentavos;
    }

    public async Task<ResultadoDaAtribuicao> DesfazerAlcanceAsync(QuemEdita quem, Guid gasto, int versao, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is null || !await ConheceAsync(conta, leitura, gasto, cancelamento)) return ResultadoDaAtribuicao.NaoEncontrada;
        var permissao = AlcanceDaEdicao.Conferir(quem, leitura, gasto, EdicaoComDesfazer.Atribuicao, EdicaoComDesfazer.Divisao);
        if (Recusar(permissao) is { } fora) return fora;
        var edicao = await banco.EdicoesDeRecorrencia.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == gasto && item.VersaoConfirmada == versao, cancelamento);
        if (edicao is null || PixEOutros.Repeticao(leitura, gasto) is not { } repeticao || !AtribuirCompra.PodeEditar(leitura, gasto) ||
            leitura.Atribuicoes.GetValueOrDefault(gasto, Atribuicao.Inicial).Versao != versao ||
            await JaCriadoMudouAsync(conta, leitura, gasto, versao, cancelamento))
            return ResultadoDaAtribuicao.Conflito;

        var proximos = edicao.ProximosAnteriores();
        var criados = await DestinosDosJaCriadosAsync(conta, leitura, gasto, versao, repeticao, proximos, new HashSet<Guid>(), cancelamento);
        if (ProximosDeOutraPessoa(quem, permissao, leitura, repeticao, criados.Keys)) return ResultadoDaAtribuicao.ProximosDeOutraPessoa;
        await GravarEstadoAsync(conta, gasto, new(edicao.ResponsavelAnteriorId ?? Responsavel.Voce.Id, null), cancelamento);
        GravarProximos(await RecorrenciaAsync(conta, repeticao.Id, cancelamento), proximos);
        await DevolverJaCriadosAsync(conta, criados, cancelamento);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return ResultadoDaAtribuicao.Salva;
    }

    /// <summary>
    /// As outras parcelas da operação que dividiu esta. Vazio quando a divisão atual foi feita só nela: a versão
    /// gravada pela operação deixa de coincidir a cada edição individual.
    /// </summary>
    private async Task<Guid[]> DivididasJuntoAsync(ContaId conta, LeituraPersistida leitura, Guid lancamento,
        int versao, CancellationToken cancelamento)
    {
        var alvos = await (
            from desta in banco.AlvosDeParcelas
            join operacao in banco.OperacoesDeParcelas
                on new { desta.ContaId, desta.OperacaoId } equals new { operacao.ContaId, operacao.OperacaoId }
            join alvo in banco.AlvosDeParcelas
                on new { desta.ContaId, desta.OperacaoId } equals new { alvo.ContaId, alvo.OperacaoId }
            where desta.ContaId == conta.Valor && desta.LancamentoId == lancamento && desta.VersaoConfirmada == versao &&
                operacao.Acao == EdicaoDeParcelas.Dividir && alvo.LancamentoId != lancamento
            select alvo).AsNoTracking().ToListAsync(cancelamento);
        return [.. PlanoDeParcelas.ComADivisaoDaOperacao(leitura, alvos.Select(Gravado))];
    }

    private static AlvoGravado Gravado(AlvoDeParcelasPersistido alvo) =>
        new(alvo.LancamentoId, alvo.Mes, alvo.Centavos, alvo.VersaoConfirmada);

    public async Task<RespostaDeParcelas<GravacaoDeParcelas>> EditarParcelasAsync(QuemEdita quem, Guid ancora,
        PedidoDeParcelas pedido, bool atualizacaoEmAndamento, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        // Com a trava de escrita, nada muda entre conferir a versão e gravar todas as parcelas.
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is not null && Recusar(AlcanceDaEdicao.Conferir(quem, leitura, ancora)) is { } fora) return new(fora);
        var conteudo = pedido.Conteudo(ancora);
        var anterior = await banco.OperacoesDeParcelas.AsNoTracking().SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.OperacaoId == pedido.OperacaoId, cancelamento);
        if (anterior is not null)
            return anterior.Pedido != conteudo ? Conflito("Este pedido já foi usado em outra edição. Cancele e escolha de novo.")
                : new(ResultadoDaAtribuicao.Salva, new(anterior.Estado, await banco.AlvosDeParcelas.CountAsync(
                    item => item.ContaId == conta.Valor && item.OperacaoId == pedido.OperacaoId, cancelamento)));

        if (leitura is null) return RespostaDeParcelas<GravacaoDeParcelas>.NaoEncontrada;
        var resposta = PlanoDeParcelas.Criar(leitura, ancora, pedido, atualizacaoEmAndamento);
        if (resposta.Valor is not { } plano) return new(resposta.Resultado, Motivo: resposta.Motivo);
        var alterados = plano.Alvos.Where(alvo => alvo.Altera).ToArray();
        if (alterados.Length == 0) return Conflito("Todas as parcelas já estão assim.");

        if (plano.Novo is { } novo) CadastrarSeForNovo(conta, leitura, novo);
        banco.OperacoesDeParcelas.Add(new()
        {
            ContaId = conta.Valor, OperacaoId = pedido.OperacaoId, Acao = pedido.Edicao.Acao, AncoraId = ancora,
            Pedido = conteudo, Estado = EstadoDaOperacao.Confirmada,
        });
        foreach (var (ocorrencia, atual, proposto) in alterados)
        {
            var versao = await GravarEstadoAsync(conta, ocorrencia.Id, proposto, cancelamento);
            banco.AlvosDeParcelas.Add(new()
            {
                ContaId = conta.Valor, OperacaoId = pedido.OperacaoId, LancamentoId = ocorrencia.Id,
                Mes = ocorrencia.Cobranca.Mes!, Centavos = ocorrencia.Cobranca.Centavos,
                VersaoConfirmada = versao, ResponsavelAnteriorId = ParaBanco(atual.ResponsavelId),
                PrimeiroAnteriorId = atual.Divisao is { } primeira ? ParaBanco(primeira.PrimeiroResponsavelId) : null,
                SegundoAnteriorId = atual.Divisao is { } segunda ? ParaBanco(segunda.SegundoResponsavelId) : null,
                PrimeiraParteAnterior = atual.Divisao?.PrimeiraParteCentavos,
                SegundaParteAnterior = atual.Divisao?.SegundaParteCentavos,
            });
        }
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new(ResultadoDaAtribuicao.Salva, new(EstadoDaOperacao.Confirmada, alterados.Length));

        static RespostaDeParcelas<GravacaoDeParcelas> Conflito(string motivo) =>
            RespostaDeParcelas<GravacaoDeParcelas>.Conflito(motivo);
    }

    public async Task<RespostaDeParcelas<GravacaoDeParcelas>> DesfazerParcelasAsync(
        QuemEdita quem, Guid operacao, bool atualizacaoEmAndamento, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var registro = await banco.OperacoesDeParcelas.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.OperacaoId == operacao, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (registro is null || leitura is null) return RespostaDeParcelas<GravacaoDeParcelas>.NaoEncontrada;
        var alvos = await banco.AlvosDeParcelas.AsNoTracking().Where(
            item => item.ContaId == conta.Valor && item.OperacaoId == operacao).ToListAsync(cancelamento);
        var parcelas = leitura.Cobrancas.ToDictionary(item => item.Id);
        if (!quem.EhAdm && !alvos.All(alvo => parcelas.TryGetValue(alvo.LancamentoId, out var parcela) && AlcanceDaEdicao.Alcanca(quem, leitura, parcela)))
            return RespostaDeParcelas<GravacaoDeParcelas>.NaoEncontrada;
        var desfeita = new RespostaDeParcelas<GravacaoDeParcelas>(
            ResultadoDaAtribuicao.Salva, new(EstadoDaOperacao.Desfeita, alvos.Count));
        if (registro.Estado == EstadoDaOperacao.Desfeita) return desfeita;
        if (PlanoDeParcelas.RecusarDesfazer(leitura, alvos.Select(Gravado), atualizacaoEmAndamento) is { } motivo)
            return RespostaDeParcelas<GravacaoDeParcelas>.Conflito(motivo);

        foreach (var alvo in alvos)
            await GravarEstadoAsync(conta, alvo.LancamentoId, alvo.EstadoAnterior(), cancelamento);
        registro.Estado = EstadoDaOperacao.Desfeita;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return desfeita;
    }

    public async Task<GravacaoDoGasto> CadastrarGastoAsync(QuemEdita quem, CadastroDeGasto gasto, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        if (await LerAsync(conta, cancelamento) is not { } leitura) return new(ResultadoDaAtribuicao.NaoEncontrada);
        // O ID vem antes das outras regras: repetir um pedido salvo não pode falhar porque o dia mudou.
        if (await banco.Cobrancas.AnyAsync(item => item.Id == gasto.Id, cancelamento))
        {
            var gravado = leitura.Cobrancas.FirstOrDefault(item => item.Id == gasto.Id);
            if (gravado is not null && PixEOutros.EhOMesmo(leitura, gravado, gasto)) return new(ResultadoDaAtribuicao.Salva);
            return new(Recusar(AlcanceDaEdicao.Conferir(quem, leitura, gravado, gasto.Id)) ?? ResultadoDaAtribuicao.Conflito);
        }
        if (PixEOutros.Recusar(gasto, leitura.Hoje) is { } recusa) return new(ResultadoDaAtribuicao.Conflito, recusa);
        if (leitura.Responsaveis.Append(Responsavel.Voce).All(item => item.Id != gasto.ResponsavelId))
            return new(ResultadoDaAtribuicao.NaoEncontrada);

        var descricao = PixEOutros.Aparar(gasto.Descricao);
        Guid? recorrencia = PixEOutros.EhRecorrente(gasto) ? Guid.NewGuid() : null;
        if (recorrencia is { } id)
            banco.Recorrencias.Add(new()
            {
                ContaId = conta.Valor, Id = id, Descricao = descricao, Centavos = gasto.ValorCentavos, PrimeiraData = gasto.Data,
                Frequencia = gasto.Frequencia!, ResponsavelId = ParaBanco(gasto.ResponsavelId),
            });
        await AdicionarGastoAsync(conta, gasto.Id, descricao, gasto.ValorCentavos, gasto.Data, gasto.Tipo, new(gasto.ResponsavelId, null), recorrencia, cancelamento);
        return new(ResultadoDaAtribuicao.Salva, Marcas: await ConcluirAsync(quem, transacao, cancelamento));
    }

    public async Task GravarRepeticoesAsync(ContaId conta, CancellationToken cancelamento)
    {
        // Com a trava de escrita, a segunda de duas consultas simultâneas já encontra os meses gravados pela primeira.
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        if (await LerAsync(conta, cancelamento) is not { } leitura) return;
        foreach (var (recorrencia, data) in PixEOutros.RepeticoesQueFaltam(leitura))
            await AdicionarGastoAsync(conta, Guid.NewGuid(), recorrencia.Descricao, recorrencia.Centavos, data,
                ClassificacaoDaCompra.Recorrente, recorrencia.Proximos, recorrencia.Id, cancelamento);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    /// <summary>O gasto nasce na versão do cadastro, já com o tipo, o responsável e a divisão.</summary>
    private async Task AdicionarGastoAsync(ContaId conta, Guid id, string descricao, long centavos, DateOnly data, string tipo,
        EstadoDaParcela estado, Guid? recorrencia, CancellationToken cancelamento)
    {
        banco.Cobrancas.Add(new()
        {
            Id = id, ContaId = conta.Valor, Referencia = $"manual:{id}", Descricao = descricao,
            Data = data, Centavos = centavos, Natureza = Natureza.Compra, Manual = true, ForaDoCartao = true,
            RecorrenciaId = recorrencia, RecorrenciaMes = recorrencia is null ? null : Recorrencia.MesDe(data),
        });
        banco.Atribuicoes.Add(new()
        {
            ContaId = conta.Valor, LancamentoId = id, ResponsavelId = ParaBanco(estado.ResponsavelId), Versao = PixEOutros.VersaoDoCadastro,
        });
        if (estado.Divisao is { } partes) await GravarPartesAsync(conta, id, partes, cancelamento);
        banco.Tipos.Add(new() { ContaId = conta.Valor, LancamentoId = id, Tipo = tipo, Versao = PixEOutros.VersaoDoCadastro });
    }

    public async Task<ResultadoDaAtribuicao> RemoverGastoAsync(QuemEdita quem, Guid gasto, string? alcance, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        if (await GastoAsync(conta, gasto, cancelamento) is not { } gravado) return ResultadoDaAtribuicao.NaoEncontrada;
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is null) return ResultadoDaAtribuicao.NaoEncontrada;
        var permissao = AlcanceDaEdicao.Conferir(quem, leitura, gravado.ParaDominio(), gasto, EdicaoComDesfazer.Cadastro);
        if (Recusar(permissao) is { } fora) return fora;
        // Repetir a remoção que já encerrou a repetição encontra um gasto que não se repete mais e não muda nada.
        if (gravado.RecorrenciaId is { } id && await RecorrenciaAsync(conta, id, cancelamento) is { UltimoMes: null } recorrencia)
        {
            if (alcance is null) return ResultadoDaAtribuicao.FaltaAlcance;
            if (alcance == AlcanceDoGasto.EsteEProximos)
            {
                var criados = await PosterioresAsync(gravado, cancelamento);
                if (ProximosDeOutraPessoa(quem, permissao, leitura, leitura.Recorrencias[id], criados.Select(item => item.Id)))
                    return ResultadoDaAtribuicao.ProximosDeOutraPessoa;
                recorrencia.UltimoMes = MesAnterior(gravado);
                await EncerrarProximosAsync(gravado, cancelamento);
            }
        }
        // A versão nova invalida o comprovante, que só vale uma vez.
        if (permissao == Permissao.PorComprovante) await AvancarVersaoAsync(conta, gasto, cancelamento);
        gravado.Desfecho = DesfechoDoAjuste.Removido;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return ResultadoDaAtribuicao.Salva;
    }

    /// <summary>O responsável, a divisão e o tipo ficam gravados, por isso o gasto restaurado volta como estava.</summary>
    public async Task<ResultadoDaAtribuicao> RestaurarGastoAsync(QuemEdita quem, Guid gasto, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        if (await GastoAsync(conta, gasto, cancelamento) is not { } gravado || await LerAsync(conta, cancelamento) is not { } leitura)
            return ResultadoDaAtribuicao.NaoEncontrada;
        var permissao = AlcanceDaEdicao.Conferir(quem, leitura, gravado.ParaDominio(), gasto);
        if (Recusar(permissao) is { } fora) return fora;
        // Foi a remoção deste mês que encerrou a repetição. Um mês removido sozinho não mexe nela.
        if (gravado.RecorrenciaId is { } id && await RecorrenciaAsync(conta, id, cancelamento) is { UltimoMes: { } ultimo } recorrencia &&
            ultimo == MesAnterior(gravado))
        {
            var criados = await PosterioresAsync(gravado, cancelamento);
            if (ProximosDeOutraPessoa(quem, permissao, leitura, leitura.Recorrencias[id], criados.Select(item => item.Id)))
                return ResultadoDaAtribuicao.ProximosDeOutraPessoa;
            recorrencia.UltimoMes = null;
            await RetomarProximosAsync(gravado, cancelamento);
        }
        gravado.Desfecho = null;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return ResultadoDaAtribuicao.Salva;
    }

    private Task<CobrancaPersistida?> GastoAsync(ContaId conta, Guid gasto, CancellationToken cancelamento) =>
        banco.Cobrancas.SingleOrDefaultAsync(item => item.ContaId == conta.Valor && item.Id == gasto && item.ForaDoCartao, cancelamento);

    /// <summary>O último mês da repetição quando a ADM remove este gasto e os próximos.</summary>
    private static string MesAnterior(CobrancaPersistida gasto) => Recorrencia.MesDe(gasto.Data.AddMonths(-1));

    public async Task<GravacaoDoTipo> ClassificarAsync(
        QuemEdita quem, Guid lancamento, EscolhaDeTipo escolha, CancellationToken cancelamento)
    {
        var conta = quem.Conta;
        // Com a trava de escrita, a versão conferida continua a mesma até a gravação.
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var leitura = await LerAsync(conta, cancelamento);
        if (leitura is null || !await ConheceAsync(conta, leitura, lancamento, cancelamento))
            return new(ResultadoDaAtribuicao.NaoEncontrada);
        var permissao = AlcanceDaEdicao.Conferir(quem, leitura, lancamento);
        if (Recusar(permissao) is { } fora) return new(fora);
        if (ClassificarCompra.Encontrar(leitura, lancamento, escolha.VersaoEsperada) is not { Classificacao: var atual })
            return new(ResultadoDaAtribuicao.Conflito);
        if (atual.Tipo == escolha.Tipo) return new(ResultadoDaAtribuicao.Salva, new(atual.Tipo, atual.Versao));

        var gasto = await GastoAsync(conta, lancamento, cancelamento);
        // Parar a repetição tira os próximos meses, e voltar a repetir os traz de novo.
        var alvo = gasto is null ? null : escolha.Tipo == ClassificacaoDaCompra.Recorrente ? PixEOutros.RepeticaoParada(leitura, lancamento)
            : PixEOutros.Repeticao(leitura, lancamento);
        if (alvo is not null && ProximosDeOutraPessoa(quem, permissao, leitura, alvo, (await PosterioresAsync(gasto!, cancelamento)).Select(item => item.Id)))
            return new(ResultadoDaAtribuicao.ProximosDeOutraPessoa);

        var tipo = await banco.Tipos.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == lancamento, cancelamento);
        if (tipo is null)
        {
            tipo = new() { ContaId = conta.Valor, LancamentoId = lancamento };
            banco.Tipos.Add(tipo);
        }
        tipo.Tipo = escolha.Tipo;
        tipo.Versao = atual.Versao + 1;
        if (gasto is not null)
        {
            if (escolha.Tipo == ClassificacaoDaCompra.Recorrente) await RepetirAsync(conta, leitura, gasto, cancelamento);
            // O mês do gasto continua. Os que já vieram depois dele saem, e o seguinte não vem.
            else if (alvo is not null)
            {
                (await RecorrenciaAsync(conta, alvo.Id, cancelamento)).UltimoMes = Recorrencia.MesDe(gasto.Data);
                await EncerrarProximosAsync(gasto, cancelamento);
            }
        }
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new(ResultadoDaAtribuicao.Salva, new(tipo.Tipo, tipo.Versao));
    }

    /// <summary>
    /// Passa a repetir o gasto todo mês, com o responsável e a divisão que ele tem agora. Uma repetição parada neste mesmo
    /// gasto volta como era, com a frequência e os próximos dela, porque é assim que o aviso desfaz a troca. Se ela só parou
    /// depois, os meses seguintes já existem, e uma repetição nova criaria cada um de novo.
    /// </summary>
    private async Task RepetirAsync(ContaId conta, LeituraPersistida leitura, CobrancaPersistida gasto, CancellationToken cancelamento)
    {
        if (PixEOutros.RepeticaoParada(leitura, gasto.Id) is { } parada)
        {
            (await RecorrenciaAsync(conta, parada.Id, cancelamento)).UltimoMes = null;
            await RetomarProximosAsync(gasto, cancelamento);
            return;
        }
        if (gasto.RecorrenciaId is { } id && leitura.Recorrencias[id] is var atual &&
            (atual.Repete || string.CompareOrdinal(atual.UltimoMes, Recorrencia.MesDe(gasto.Data)) > 0)) return;
        var atribuicao = leitura.Atribuicoes.GetValueOrDefault(gasto.Id, Atribuicao.Inicial);
        var nova = new RecorrenciaPersistida
        {
            ContaId = conta.Valor, Id = Guid.NewGuid(), Descricao = gasto.Descricao, Centavos = gasto.Centavos, PrimeiraData = gasto.Data,
            Frequencia = Recorrencia.TodoMes, ResponsavelId = ParaBanco(atribuicao.ResponsavelId),
        };
        banco.Recorrencias.Add(nova);
        (gasto.RecorrenciaId, gasto.RecorrenciaMes) = (nova.Id, Recorrencia.MesDe(gasto.Data));
        await banco.SaveChangesAsync(cancelamento);
        // O gasto e os próximos ficam divididos junto. Desfazer a divisão dele volta os próximos também.
        if (leitura.Divisoes.GetValueOrDefault(gasto.Id) is { } partes)
            await EditarProximosAsync(conta, gasto.Id, nova.ParaDominio([]), new(atribuicao.ResponsavelId, partes),
                atribuicao.ResponsavelId, atribuicao.Versao, cancelamento);
    }

    /// <summary>Deixa a parcela no estado pedido e devolve a versão dessa escrita.</summary>
    private async Task<int> GravarEstadoAsync(
        ContaId conta, Guid lancamento, EstadoDaParcela estado, CancellationToken cancelamento)
    {
        var atribuicao = await AvancarVersaoAsync(conta, lancamento, cancelamento);
        atribuicao.ResponsavelId = ParaBanco(estado.ResponsavelId);
        atribuicao.Propria = estado.Propria;
        if (estado.Divisao is { } partes)
            await GravarPartesAsync(conta, lancamento, partes, cancelamento);
        else if (await banco.Divisoes.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == lancamento, cancelamento) is { } divisao)
            banco.Divisoes.Remove(divisao);
        return atribuicao.Versao;
    }

    private async Task GravarPartesAsync(ContaId conta, Guid lancamento, Divisao partes, CancellationToken cancelamento)
    {
        var divisao = await banco.Divisoes.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == lancamento, cancelamento);
        if (divisao is null)
        {
            divisao = new() { ContaId = conta.Valor, LancamentoId = lancamento };
            banco.Divisoes.Add(divisao);
        }
        divisao.PrimeiroResponsavelId = ParaBanco(partes.PrimeiroResponsavelId);
        divisao.SegundoResponsavelId = ParaBanco(partes.SegundoResponsavelId);
        divisao.PrimeiraParteCentavos = partes.PrimeiraParteCentavos;
        divisao.SegundaParteCentavos = partes.SegundaParteCentavos;
    }

    private void CadastrarSeForNovo(ContaId conta, LeituraPersistida leitura, Responsavel responsavel)
    {
        if (responsavel == Responsavel.Voce || leitura.Responsaveis.Contains(responsavel)) return;
        banco.Responsaveis.Add(new()
        {
            ContaId = conta.Valor, Id = responsavel.Id, Nome = responsavel.Nome,
            NomeNormalizado = Responsavel.Chave(responsavel.Nome),
        });
    }

    /// <summary>A conta tem o lançamento, e o mês dele pode ser aberto. O gasto removido também é conhecido.</summary>
    private async Task<bool> ConheceAsync(
        ContaId conta, LeituraPersistida leitura, Guid lancamento, CancellationToken cancelamento) =>
        !LancamentosEditaveis.EmMesIndisponivel(leitura, lancamento) && await banco.Cobrancas.AnyAsync(item => item.ContaId == conta.Valor && item.Id == lancamento, cancelamento) ||
        LancamentosEditaveis.ComprasComSugestao(leitura).SelectMany(bloco => bloco.Itens).Any(item => item.Sugestao && item.Id == lancamento);

    /// <summary>Atribuir, dividir e desfazer usam a mesma versão, por isso uma edição sempre percebe a outra.</summary>
    private async Task<AtribuicaoPersistida> AvancarVersaoAsync(ContaId conta, Guid lancamento, CancellationToken cancelamento)
    {
        // A mesma gravação pode editar o lançamento duas vezes antes de salvar, e a consulta não vê o que ainda não foi salvo.
        var atribuicao = banco.Atribuicoes.Local.SingleOrDefault(item => item.ContaId == conta.Valor && item.LancamentoId == lancamento)
            ?? await banco.Atribuicoes.SingleOrDefaultAsync(
                item => item.ContaId == conta.Valor && item.LancamentoId == lancamento, cancelamento);
        if (atribuicao is null)
        {
            atribuicao = new() { ContaId = conta.Valor, LancamentoId = lancamento };
            banco.Atribuicoes.Add(atribuicao);
        }
        atribuicao.Versao++;
        return atribuicao;
    }

    private static Guid? ParaBanco(Guid responsavel) => responsavel == Responsavel.Voce.Id ? null : responsavel;

    public async Task GravarAsync(ContaId conta, LeituraBancaria leitura, DateTimeOffset instante, CancellationToken cancelamento)
    {
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var estado = await banco.Contas.SingleOrDefaultAsync(item => item.Id == conta.Valor, cancelamento);
        if (estado is null)
        {
            estado = new ContaPersistida { Id = conta.Valor };
            banco.Contas.Add(estado);
        }

        var incompletas = leitura.Cobertura.Where(origem => !origem.Completa)
            .Select(origem => (origem.Conexao, origem.Credito)).ToHashSet();
        var completos = leitura.Cobertura.Where(origem => origem.Completa && origem.Credito is not null &&
                !incompletas.Contains((origem.Conexao, null)) && !incompletas.Contains((origem.Conexao, origem.Credito)))
            .Select(origem => (origem.Conexao, origem.Credito)).ToHashSet();
        estado.UltimaTentativa = instante;
        var faturas = await GravarFaturasAsync(conta, leitura.Faturas, cancelamento);
        var (recebidos, abertos, vazias) = await GravarCobrancasAsync(conta, leitura, faturas, completos, cancelamento);
        leitura = leitura with { Ciclos = [.. leitura.Ciclos, .. abertos] };
        estado.HouveDadosNaTentativa = recebidos.Count > 0 ||
            leitura.Ciclos.Any(ciclo => ciclo.Aberto && completos.Contains((ciclo.Conexao, ciclo.Credito)));
        if (estado.HouveDadosNaTentativa)
            estado.UltimaLeituraUtil = instante;
        var ciclos = await banco.Ciclos.Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
        foreach (var ciclo in leitura.Ciclos)
        {
            if (!ciclo.Aberto)
            {
                foreach (var fechado in ciclos.Where(item => item.Conexao == ciclo.Conexao &&
                    item.Credito == ciclo.Credito && item.Mes == ciclo.Mes))
                {
                    fechado.Aberto = false;
                    fechado.Vencimento = ciclo.Vencimento ?? fechado.Vencimento;
                }
                continue;
            }
            var existente = ciclos.Find(item => item.Conexao == ciclo.Conexao && item.Credito == ciclo.Credito &&
                item.Final == ciclo.Final && item.Mes == ciclo.Mes);
            if (existente is null)
            {
                existente = new CicloPersistido
                {
                    Id = Guid.NewGuid(), ContaId = conta.Valor, Conexao = ciclo.Conexao,
                    Credito = ciclo.Credito, Final = ciclo.Final, Mes = ciclo.Mes,
                };
                banco.Ciclos.Add(existente);
                ciclos.Add(existente);
            }
            existente.Instituicao = ciclo.Instituicao;
            existente.Aberto = true;
            existente.DadosConfirmados |= completos.Contains((ciclo.Conexao, ciclo.Credito));
            existente.Bandeira = ciclo.Bandeira ?? existente.Bandeira;
            existente.Vencimento = ciclo.Vencimento ?? existente.Vencimento;
        }

        // Só as calculadas tinham aberto essas faturas. Sem elas, o Finny não pode parar em um mês vazio.
        foreach (var ciclo in ciclos.Where(item => item.Aberto && vazias.Contains((item.Conexao, item.Credito, item.Mes)) &&
            !leitura.Ciclos.Any(aberto => aberto.Aberto && (aberto.Conexao, aberto.Credito, aberto.Mes) == (item.Conexao, item.Credito, item.Mes))).ToArray())
        {
            ciclos.Remove(ciclo);
            banco.Ciclos.Remove(ciclo);
        }
        foreach (var ciclo in ciclos.Where(item => item.Aberto && faturas.Fechou((item.Conexao, item.Credito), item.Mes)))
            ciclo.Aberto = false;

        DatarCartoes(ciclos, leitura, recebidos, completos, instante);

        await banco.Origens.Where(item => item.ContaId == conta.Valor).ExecuteDeleteAsync(cancelamento);
        banco.Origens.AddRange(leitura.Cobertura.Select(origem => new OrigemPersistida
        {
            Id = Guid.NewGuid(), ContaId = conta.Valor, Conexao = origem.Conexao,
            Credito = origem.Credito, Nome = origem.Nome, Completa = origem.Completa, Motivo = origem.Motivo,
        }));
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    /// <summary>Registra o que esta tentativa provou sobre cada cartão. Os cartões omitidos mantêm as datas anteriores.</summary>
    private void DatarCartoes(IEnumerable<CicloPersistido> ciclos, LeituraBancaria leitura,
        HashSet<(ChaveDoCartao Cartao, string Mes)> recebidos, HashSet<(string, string?)> completos, DateTimeOffset instante)
    {
        var trazidos = leitura.Ciclos.Where(ciclo => ciclo.Aberto).Select(ciclo => (ChaveDoCartao.De(ciclo), ciclo.Mes)).ToHashSet();
        // O contexto já tem todas as cobranças da conta, com as alterações desta importação.
        var cobrancas = banco.Cobrancas.Local.Select(item => item.ParaDominio()).ToArray();
        foreach (var ciclo in ciclos.Where(item => item.Aberto))
        {
            var cartao = new ChaveDoCartao(ciclo.Conexao, ciclo.Credito, ciclo.Final);
            var confirmado = trazidos.Contains((cartao, ciclo.Mes)) && completos.Contains((ciclo.Conexao, ciclo.Credito));
            if (confirmado) ciclo.UltimaLeituraConfirmada = instante.ToUnixTimeMilliseconds();
            if (recebidos.Contains((cartao, ciclo.Mes)) || (confirmado &&
                !CobrancasPendentes.DoVencimento(cobrancas, ciclo.Mes).Any(item => CobrancasPendentes.Afeta(item, cartao))))
                ciclo.UltimaLeituraUtil = instante.ToUnixTimeMilliseconds();
        }
    }

    /// <summary>Guarda as faturas recebidas e devolve todas as já conhecidas. Uma lista incompleta não apaga nenhuma.</summary>
    private async Task<FaturasDoBanco> GravarFaturasAsync(
        ContaId conta, IReadOnlyList<FaturaFechada> recebidas, CancellationToken cancelamento)
    {
        var salvas = await banco.FaturasFechadas.Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => (item.Conexao, item.Referencia), cancelamento);
        foreach (var fatura in recebidas)
        {
            if (!salvas.TryGetValue((fatura.Conexao, fatura.Referencia), out var salva))
            {
                salva = new() { ContaId = conta.Valor, Conexao = fatura.Conexao, Referencia = fatura.Referencia };
                banco.FaturasFechadas.Add(salva);
                salvas.Add((fatura.Conexao, fatura.Referencia), salva);
            }
            salva.Credito = fatura.Credito;
            salva.Vencimento = fatura.Vencimento;
            salva.Fechamento = fatura.Fechamento ?? salva.Fechamento;
            salva.TotalCentavos = fatura.TotalCentavos ?? salva.TotalCentavos;
        }
        return new(salvas.Values.Select(item => item.ParaDominio()));
    }

    /// <summary>
    /// Devolve os cartões e vencimentos que receberam cobranças contabilizáveis nesta tentativa, as faturas em aberto
    /// em que as cobranças caíram e as que só tinham parcelas calculadas e ficaram sem nenhuma.
    /// </summary>
    private async Task<(HashSet<(ChaveDoCartao Cartao, string Mes)> Recebidos, IReadOnlyList<CicloBancario> Abertos,
        HashSet<(string Conexao, string Credito, string Mes)> Vazias)> GravarCobrancasAsync(
        ContaId conta, LeituraBancaria leitura, FaturasDoBanco faturas, HashSet<(string, string?)> completos, CancellationToken cancelamento)
    {
        var cobrancas = await banco.Cobrancas.Where(item => item.ContaId == conta.Valor)
            .OrderBy(item => item.Conexao).ThenBy(item => item.Referencia)
            .ToDictionaryAsync(item => item.Id, cancelamento);
        var referencias = await banco.Referencias.Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
        var alternativas = referencias.ToLookup(item => item.LancamentoId, item => item.Referencia);
        var recebidas = referencias.Select(item => (item.Conexao, item.Referencia)).ToHashSet();
        var pendentes = cobrancas.Values.Where(item => !item.Manual && item.MotivoPendente == "identidade")
            .ToDictionary(item => (item.Conexao, item.Referencia));
        var conciliaveis = cobrancas.Values.Where(item => item is { Manual: false, Calculada: false } && item.MotivoPendente != "identidade")
            .Select(item => new OcorrenciaConciliavel(item.Id, item.ParaDominio().Cobranca,
                [item.Referencia, .. alternativas[item.Id]])).ToArray();

        var vazias = cobrancas.Values.Where(item => item is { Calculada: true, Desfecho: null } && completos.Contains((item.Conexao, item.Credito)))
            .Select(item => (item.Conexao, item.Credito, item.Mes!)).ToHashSet();
        var recebidasAgora = new HashSet<Guid>();
        var chegada = await ResponsavelNaChegada.LerAsync(banco, conta, cancelamento);
        var calculadas = new CalculadasPersistidas(banco, conta, chegada);
        foreach (var decisao in ConciliarCobrancas.Resolver(conciliaveis, leitura, CalculadasPersistidas.Salvas(cobrancas.Values)))
        {
            var origem = decisao.Cobranca;
            var referencia = (origem.Conexao, origem.Referencia);
            pendentes.TryGetValue(referencia, out var pendente);
            var novo = !cobrancas.ContainsKey(decisao.Id);
            if (cobrancas.TryGetValue(decisao.Id, out var item))
            {
                if (pendente is not null && pendente.Id != item.Id) banco.Cobrancas.Remove(pendente);
                if (item.Calculada)
                {
                    await calculadas.AjustarDivisaoAsync(item, origem.Centavos, cancelamento);
                    CalculadasPersistidas.PassarParaOBanco(item, origem.Referencia);
                }
                else if (item.Referencia != origem.Referencia && recebidas.Add(referencia))
                    banco.Referencias.Add(new()
                    {
                        ContaId = conta.Valor, Conexao = origem.Conexao, Referencia = origem.Referencia,
                        LancamentoId = item.Id,
                    });
            }
            else
            {
                item = pendente ?? new CobrancaPersistida
                {
                    Id = decisao.Id, ContaId = conta.Valor, Conexao = origem.Conexao,
                    Referencia = origem.Referencia,
                };
                if (pendente is null) banco.Cobrancas.Add(item);
                cobrancas.Add(decisao.Id, item);
            }
            AtualizarCobranca(item, origem, decisao.IdentidadePendente);
            // A que espera a conciliação pode ser cópia de outra e sair. Ela só recebe a pessoa quando fica.
            if (novo && !decisao.IdentidadePendente) chegada.Atribuir(item);
            recebidasAgora.Add(item.Id);
        }

        var mudaram = DecidirMeses(cobrancas.Values.Where(item => item is { Manual: false, Calculada: false }), recebidasAgora, faturas, completos);
        // A conta com uma cobrança de fatura que o banco ainda não enviou espera por ela para calcular e confirmar parcelas.
        var contasComFaturasConhecidas = completos.Except(cobrancas.Values.Where(item => item is
            { Manual: false, Calculada: false, FaturaOficial: { } oficial, Natureza: not Natureza.Pagamento } &&
            !faturas.Conhece((item.Conexao, item.Credito), oficial)).Select(item => (item.Conexao, (string?)item.Credito))).ToHashSet();
        var planejadas = await calculadas.CompletarAsync(cobrancas, faturas, contasComFaturasConhecidas, cancelamento);
        // Vem antes da conferência, para o ajuste manual e o crédito do banco não entrarem juntos na soma.
        await SubstituirEstornosManuaisAsync(conta, cobrancas.Values, [.. recebidasAgora.Select(id => cobrancas[id]).Where(item =>
            item is { Natureza: Natureza.Estorno, MotivoPendente: null } &&
            EstornosParcelados.Identificar(item.ParaDominio().Cobranca) is not null).Select(item => item.Id)], cancelamento);
        Registrar(CalculadasPersistidas.Conferir(cobrancas, recebidasAgora, faturas, contasComFaturasConhecidas));
        var completadas = planejadas.Where(item => item.Desfecho is null);
        // A resposta da pessoa abre o cartão só na consulta, por isso não conta aqui. A cobrança que já traz a referência de uma
        // fatura que não chegou mantém o banco aberto.
        var emAberto = cobrancas.Values.Where(item => item is { Manual: false, Calculada: false } && (recebidasAgora.Contains(item.Id) || mudaram.Contains(item.Id)) &&
            item.Mes is not null && item.ParaDominio().Cobranca.Mes == item.Mes &&
            !faturas.Fechou((item.Conexao, item.Credito), item.Mes)).ToArray();
        vazias.ExceptWith(cobrancas.Values.Where(item => item is { Manual: false, Desfecho: null })
            .Select(item => (item.Conexao, item.Credito, item.ParaDominio().Cobranca.Mes!)));
        return ([.. emAberto.Where(item => recebidasAgora.Contains(item.Id) && item.Natureza != Natureza.Pagamento && item.MotivoPendente is null)
            .Select(item => (new ChaveDoCartao(item.Conexao, item.Credito, item.Final), item.Mes!))], AbrirCiclos(leitura, [.. emAberto, .. completadas]), vazias);
    }

    /// <summary>Só o vencimento e a diferença. O log não leva loja, conta nem conexão.</summary>
    private void Registrar(IReadOnlyList<FaturaSemConfirmacao> faturas)
    {
        foreach (var (vencimento, diferenca) in faturas)
            if (diferenca is { } centavos)
                logger.LogInformation("Fatura de {Vencimento:yyyy-MM-dd} não confirmou as parcelas calculadas. Sem elas, a diferença para o total do banco é de {DiferencaCentavos} centavos.",
                    vencimento, centavos);
            else
                logger.LogInformation("Fatura de {Vencimento:yyyy-MM-dd} não confirmou as parcelas calculadas. O banco não informou um total que sirva de prova.", vencimento);
    }

    /// <summary>Grava o mês de cada cobrança e devolve as que mudaram de mês.</summary>
    private static HashSet<Guid> DecidirMeses(IEnumerable<CobrancaPersistida> cobrancas, HashSet<Guid> recebidas,
        FaturasDoBanco faturas, HashSet<(string, string?)> completos)
    {
        var mudaram = new HashSet<Guid>();
        foreach (var conta in cobrancas.GroupBy(item => (item.Conexao, item.Credito)))
        {
            var completa = completos.Contains(conta.Key);
            // A cobrança que o banco deixou de enviar conserva o mês. Do contrário, ela passaria de uma fatura para outra sem fim.
            var meses = MesDaFatura.Decidir(faturas, [.. conta.Select(item => new CobrancaADecidir(item.Id, item.Mes,
                item.ParaDominio(), Reavaliar: completa && (item.Mes is null || recebidas.Contains(item.Id))))]);
            foreach (var item in conta)
            {
                if (item.Mes != meses[item.Id]) mudaram.Add(item.Id);
                item.Mes = meses[item.Id];
                if (item.MotivoPendente != "identidade") item.MotivoPendente = item.Mes is null ? ComprasSemVencimento.Motivo : null;
            }
        }
        return mudaram;
    }

    /// <summary>Cada mês com cobrança em aberto abre a fatura de todos os cartões da conta.</summary>
    private static CicloBancario[] AbrirCiclos(LeituraBancaria leitura, CobrancaPersistida[] emAberto) =>
        [.. leitura.Contas.SelectMany(conta =>
        {
            var daConta = emAberto.Where(item => item.Conexao == conta.Conexao && item.Credito == conta.Credito).ToArray();
            var meses = daConta.Select(item => item.Mes!).Concat(leitura.Ciclos.Where(ciclo => ciclo.Aberto &&
                ciclo.Conexao == conta.Conexao && ciclo.Credito == conta.Credito).Select(ciclo => ciclo.Mes)).Distinct();
            // Um pagamento costuma vir sem cartão e não deve criar um.
            var cartoes = conta.Cartoes.Concat(daConta.Where(item => item.Natureza != Natureza.Pagamento)
                .Select(item => new CartaoDaConta(item.Final, item.Bandeira))).DistinctBy(cartao => cartao.Final).ToArray();
            return meses.SelectMany(mes => cartoes.Select(cartao => new CicloBancario(conta.Conexao, conta.Credito, conta.Instituicao,
                cartao.Final, cartao.Bandeira, mes, conta.Vencimento is { } dia && Recorrencia.MesDe(dia) == mes ? dia : null)));
        })];

    private async Task SubstituirEstornosManuaisAsync(ContaId conta, IEnumerable<CobrancaPersistida> cobrancas,
        HashSet<Guid> estornosRecebidos, CancellationToken cancelamento)
    {
        var manuais = cobrancas.Where(item => item is { Manual: true, ForaDoCartao: false, Desfecho: null }).ToArray();
        if (manuais.Length == 0) return;

        var importados = cobrancas.Where(item => !item.Manual && item.Natureza == Natureza.Estorno &&
                item.MotivoPendente is null)
            .ToLookup(item => (Chave: EstornosParcelados.Identificar(item.ParaDominio().Cobranca), item.Parcela));
        foreach (var manual in manuais)
        {
            var chave = EstornosParcelados.Identificar(manual.ParaDominio().Cobranca);
            if (chave is null) continue;
            var correspondencias = importados[(chave, manual.Parcela)].Take(2).ToArray();
            if (correspondencias.Length == 1 && estornosRecebidos.Contains(correspondencias[0].Id))
            {
                manual.Desfecho = DesfechoDoAjuste.Substituido;
                var substituto = correspondencias[0];
                manual.CreditoSubstitutoId = substituto.Id;
                if (manual.Mes == substituto.Mes)
                    await TransferirRevisaoAsync(conta, manual.Id, substituto.Id, cancelamento);
                manual.MotivoPendente = null;
            }
            else
                manual.MotivoPendente = correspondencias.Length > 0 ? "identidade" : null;
        }
    }

    /// <summary>O crédito do banco continua oculto e com a pessoa que a ADM escolheu para o ajuste manual.</summary>
    private async Task TransferirRevisaoAsync(ContaId conta, Guid manual, Guid substituto, CancellationToken cancelamento)
    {
        var revisao = await banco.Atribuicoes.AsNoTracking().SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.LancamentoId == manual, cancelamento);
        if (revisao?.Propria == true)
            await GravarEstadoAsync(conta, substituto, new(revisao.ParaDominio().ResponsavelId, null, Propria: true), cancelamento);
        if (revisao?.OcultaDoTotal == true)
            await GravarOcultacaoAsync(conta, substituto, true, cancelamento);
    }

    private static void AtualizarCobranca(CobrancaPersistida item, CobrancaBancaria origem, bool identidadePendente)
    {
        item.Credito = origem.Credito;
        item.IdentificadorInstituicao = origem.IdentificadorInstituicao ?? item.IdentificadorInstituicao;
        item.Final = origem.Final ?? item.Final;
        item.Bandeira = origem.Bandeira ?? item.Bandeira;
        item.Descricao = origem.Descricao;
        item.Data = origem.Data;
        item.DataCompra = origem.DataCompra ?? item.DataCompra;
        item.HoraCompra = origem.HoraCompra ?? item.HoraCompra;
        item.Centavos = origem.Centavos;
        item.Natureza = origem.Natureza;
        // A referência pode chegar antes da fatura. A cobrança fica no mês em que estava, inclusive o da resposta da pessoa, que
        // deixa de valer quando o banco informa a fatura.
        if (origem.FaturaOficial is not null && origem.FaturaOficial != item.FaturaOficial)
            (item.Mes, item.FaturaOficial) = (item.ParaDominio().Cobranca.Mes, origem.FaturaOficial);
        item.Lancamento = origem.Lancamento ?? item.Lancamento;
        item.MesPrevisto = origem.MesPrevisto ?? item.MesPrevisto;
        item.Parcela = origem.Parcela ?? item.Parcela;
        item.TotalParcelas = origem.TotalParcelas ?? item.TotalParcelas;
        item.DescricaoOrigem = origem.DescricaoOrigem ?? item.DescricaoOrigem;
        item.MotivoPendente = identidadePendente ? "identidade" : null;
    }
}
