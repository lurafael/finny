using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

public sealed class LeiturasFatura(BancoFinny banco) : ILeiturasFatura
{
    public async Task<LeituraPersistida?> ConsultarAsync(ContaId conta, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        var estado = await banco.Contas.AsNoTracking().SingleOrDefaultAsync(item => item.Id == conta.Valor, cancelamento);
        if (estado is null) return null;

        var ciclos = await banco.Ciclos.AsNoTracking().Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
        var cobrancas = await banco.Cobrancas.AsNoTracking().Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
        var origens = await banco.Origens.AsNoTracking().Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new(estado.UltimaLeituraUtil, ciclos.Select(item => item.ParaDominio()).ToArray(),
            cobrancas.Select(item => item.ParaDominio()).ToArray(), origens.Select(item => item.ParaDominio()).ToArray(),
            estado.HouveDadosNaTentativa, estado.UltimaTentativa);
    }

    public async Task GravarAsync(ContaId conta, LeituraBancaria leitura, DateTimeOffset instante, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        var estado = await banco.Contas.SingleOrDefaultAsync(item => item.Id == conta.Valor, cancelamento);
        if (estado is null)
        {
            estado = new ContaPersistida { Id = conta.Valor };
            banco.Contas.Add(estado);
        }

        var completos = leitura.Cobertura.Where(origem => origem.Completa && origem.Credito is not null)
            .Select(origem => (origem.Conexao, origem.Credito)).ToHashSet();
        estado.UltimaTentativa = instante;
        var houveDados = await GravarCobrancasAsync(conta, leitura, cancelamento);
        estado.HouveDadosNaTentativa = houveDados ||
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

        await banco.Origens.Where(item => item.ContaId == conta.Valor).ExecuteDeleteAsync(cancelamento);
        banco.Origens.AddRange(leitura.Cobertura.Select(origem => new OrigemPersistida
        {
            Id = Guid.NewGuid(), ContaId = conta.Valor, Conexao = origem.Conexao,
            Credito = origem.Credito, Nome = origem.Nome, Completa = origem.Completa, Motivo = origem.Motivo,
        }));
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    private async Task<bool> GravarCobrancasAsync(ContaId conta, LeituraBancaria leitura, CancellationToken cancelamento)
    {
        var cobrancas = await banco.Cobrancas.Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.Id, cancelamento);
        var referencias = await banco.Referencias.Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
        var alternativas = referencias.ToLookup(item => item.LancamentoId, item => item.Referencia);
        var recebidas = referencias.Select(item => (item.Conexao, item.Referencia)).ToHashSet();
        var pendentes = cobrancas.Values.Where(item => item.MotivoPendente == "identidade")
            .ToDictionary(item => (item.Conexao, item.Referencia));
        var conciliaveis = cobrancas.Values.Where(item => item.MotivoPendente != "identidade")
            .Select(item => new OcorrenciaConciliavel(item.Id, item.ParaDominio().Cobranca,
                [item.Referencia, .. alternativas[item.Id]])).ToArray();

        var houveDados = false;
        foreach (var decisao in ConciliarCobrancas.Resolver(conciliaveis, leitura))
        {
            var origem = decisao.Cobranca;
            var referencia = (origem.Conexao, origem.Referencia);
            pendentes.TryGetValue(referencia, out var pendente);
            if (cobrancas.TryGetValue(decisao.Id, out var item))
            {
                if (pendente is not null && pendente.Id != item.Id) banco.Cobrancas.Remove(pendente);
                if (item.Referencia != origem.Referencia && recebidas.Add(referencia))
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
            houveDados |= origem.Mes is not null && origem.FaturaOficial is null &&
                origem.Natureza != Natureza.Pagamento && item.MotivoPendente is null;
        }
        return houveDados;
    }

    private static void AtualizarCobranca(CobrancaPersistida item, CobrancaBancaria origem, bool identidadePendente)
    {
        item.Credito = origem.Credito;
        item.IdentificadorInstituicao = origem.IdentificadorInstituicao ?? item.IdentificadorInstituicao;
        item.Final = origem.Final ?? item.Final;
        item.Bandeira = origem.Bandeira ?? item.Bandeira;
        item.Descricao = origem.Descricao;
        item.Data = origem.Data;
        item.Centavos = origem.Centavos;
        item.Natureza = origem.Natureza;
        if (origem.Mes is not null || origem.FaturaOficial is not null)
        {
            item.Mes = origem.Mes;
            item.FaturaOficial = origem.FaturaOficial;
        }
        item.Parcela = origem.Parcela ?? item.Parcela;
        item.TotalParcelas = origem.TotalParcelas ?? item.TotalParcelas;
        item.DescricaoOrigem = origem.DescricaoOrigem ?? item.DescricaoOrigem;
        item.MotivoPendente = identidadePendente ? "identidade" : item.Mes is null ? "vencimento" : null;
    }
}
