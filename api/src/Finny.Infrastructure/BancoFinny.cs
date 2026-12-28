using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

public sealed class BancoFinny(DbContextOptions<BancoFinny> options) : DbContext(options)
{
    internal DbSet<OperacaoDeLancamentos> OperacoesDeLancamentos => Set<OperacaoDeLancamentos>();
    internal DbSet<ContaPersistida> Contas => Set<ContaPersistida>();
    internal DbSet<CicloPersistido> Ciclos => Set<CicloPersistido>();
    internal DbSet<CobrancaPersistida> Cobrancas => Set<CobrancaPersistida>();
    internal DbSet<FaturaFechadaPersistida> FaturasFechadas => Set<FaturaFechadaPersistida>();
    internal DbSet<OrigemPersistida> Origens => Set<OrigemPersistida>();
    internal DbSet<ReferenciaAlternativa> Referencias => Set<ReferenciaAlternativa>();
    internal DbSet<ResponsavelPersistido> Responsaveis => Set<ResponsavelPersistido>();
    internal DbSet<AtribuicaoPersistida> Atribuicoes => Set<AtribuicaoPersistida>();
    internal DbSet<DivisaoPersistida> Divisoes => Set<DivisaoPersistida>();
    internal DbSet<TipoPersistido> Tipos => Set<TipoPersistido>();
    internal DbSet<OperacaoDeParcelasPersistida> OperacoesDeParcelas => Set<OperacaoDeParcelasPersistida>();
    internal DbSet<AlvoDeParcelasPersistido> AlvosDeParcelas => Set<AlvoDeParcelasPersistido>();
    internal DbSet<RecorrenciaPersistida> Recorrencias => Set<RecorrenciaPersistida>();
    internal DbSet<EdicaoDaRecorrenciaPersistida> EdicoesDeRecorrencia => Set<EdicaoDaRecorrenciaPersistida>();
    internal DbSet<VinculoPersistido> Vinculos => Set<VinculoPersistido>();
    internal DbSet<LimitesPersistidos> Limites => Set<LimitesPersistidos>();
    internal DbSet<AcessoPersistido> Acessos => Set<AcessoPersistido>();
    internal DbSet<EntradaPersistida> Entradas => Set<EntradaPersistida>();
    internal DbSet<SessaoPersistida> Sessoes => Set<SessaoPersistida>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.Entity<ContaPersistida>().ToTable("contas_finny");
        modelo.Entity<CicloPersistido>().ToTable("ciclos_cartao");
        modelo.Entity<CobrancaPersistida>().ToTable("lancamentos")
            .HasIndex("ContaId", "Conexao", "Referencia").IsUnique();
        modelo.Entity<CobrancaPersistida>().HasIndex("ContaId", "RecorrenciaId", "RecorrenciaMes").IsUnique();
        modelo.Entity<CobrancaPersistida>().HasIndex("ContaId", "CompraChave", "Parcela").IsUnique().HasFilter("Calculada = 1");
        modelo.Entity<FaturaFechadaPersistida>().ToTable("faturas_fechadas").HasKey("ContaId", "Conexao", "Referencia");
        modelo.Entity<FaturaFechadaPersistida>().HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId)
            .OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<OrigemPersistida>().ToTable("cobertura");
        modelo.Entity<ReferenciaAlternativa>().ToTable("referencias_alternativas")
            .HasKey("ContaId", "Conexao", "Referencia");
        modelo.Entity<ReferenciaAlternativa>().HasOne<CobrancaPersistida>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.LancamentoId })
            .HasPrincipalKey(item => new { item.ContaId, item.Id });
        modelo.Entity<ResponsavelPersistido>().ToTable("responsaveis").HasKey("ContaId", "Id");
        modelo.Entity<ResponsavelPersistido>().HasIndex("ContaId", "NomeNormalizado").IsUnique();
        modelo.Entity<ResponsavelPersistido>().HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId)
            .OnDelete(DeleteBehavior.Restrict);
        // A atribuição referencia a ocorrência sem fazer parte dela, por isso a importação não a altera.
        modelo.Entity<AtribuicaoPersistida>().ToTable("atribuicoes_lancamento").HasKey("ContaId", "LancamentoId");
        modelo.Entity<AtribuicaoPersistida>().HasOne<CobrancaPersistida>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.LancamentoId })
            .HasPrincipalKey(item => new { item.ContaId, item.Id }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<AtribuicaoPersistida>().HasOne<ResponsavelPersistido>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.ResponsavelId }).OnDelete(DeleteBehavior.Restrict);
        // A divisão detalha a atribuição, que guarda a versão e o responsável a restaurar.
        modelo.Entity<DivisaoPersistida>().ToTable("divisoes_lancamento").HasKey("ContaId", "LancamentoId");
        modelo.Entity<DivisaoPersistida>().HasOne<AtribuicaoPersistida>().WithOne()
            .HasForeignKey<DivisaoPersistida>(item => new { item.ContaId, item.LancamentoId }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<DivisaoPersistida>().HasOne<ResponsavelPersistido>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.PrimeiroResponsavelId }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<DivisaoPersistida>().HasOne<ResponsavelPersistido>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.SegundoResponsavelId }).OnDelete(DeleteBehavior.Restrict);
        // O tipo tem versão própria: trocá-lo não invalida uma edição de responsável, nem o contrário.
        modelo.Entity<TipoPersistido>().ToTable("tipos_lancamento").HasKey("ContaId", "LancamentoId");
        modelo.Entity<TipoPersistido>().HasOne<CobrancaPersistida>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.LancamentoId })
            .HasPrincipalKey(item => new { item.ContaId, item.Id }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<OperacaoDeLancamentos>().ToTable("operacoes_lancamentos").HasKey("ContaId", "Id");
        modelo.Entity<OperacaoDeParcelasPersistida>().ToTable("operacoes_parcelas").HasKey("ContaId", "OperacaoId");
        modelo.Entity<OperacaoDeParcelasPersistida>().HasOne<CobrancaPersistida>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.AncoraId })
            .HasPrincipalKey(item => new { item.ContaId, item.Id }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<AlvoDeParcelasPersistido>().ToTable("operacoes_parcelas_alvos")
            .HasKey("ContaId", "OperacaoId", "LancamentoId");
        modelo.Entity<AlvoDeParcelasPersistido>().HasOne<OperacaoDeParcelasPersistida>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.OperacaoId }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<AlvoDeParcelasPersistido>().HasOne<CobrancaPersistida>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.LancamentoId })
            .HasPrincipalKey(item => new { item.ContaId, item.Id }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<RecorrenciaPersistida>(recorrencia =>
        {
            recorrencia.ToTable("recorrencias").HasKey("ContaId", "Id");
            recorrencia.HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId).OnDelete(DeleteBehavior.Restrict);
            recorrencia.HasOne<ResponsavelPersistido>().WithMany()
                .HasForeignKey(item => new { item.ContaId, item.ResponsavelId }).OnDelete(DeleteBehavior.Restrict);
            recorrencia.HasOne<ResponsavelPersistido>().WithMany()
                .HasForeignKey(item => new { item.ContaId, item.PrimeiroResponsavelId }).OnDelete(DeleteBehavior.Restrict);
            recorrencia.HasOne<ResponsavelPersistido>().WithMany()
                .HasForeignKey(item => new { item.ContaId, item.SegundoResponsavelId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelo.Entity<EdicaoDaRecorrenciaPersistida>().ToTable("edicoes_recorrencia").HasKey("ContaId", "LancamentoId");
        modelo.Entity<EdicaoDaRecorrenciaPersistida>().HasOne<CobrancaPersistida>().WithMany()
            .HasForeignKey(item => new { item.ContaId, item.LancamentoId })
            .HasPrincipalKey(item => new { item.ContaId, item.Id }).OnDelete(DeleteBehavior.Restrict);
        modelo.Entity<VinculoPersistido>(vinculo =>
        {
            vinculo.ToTable("vinculos_cartao").HasKey("ContaId", "Conexao", "Credito", "FinalNormalizado");
            vinculo.Property(item => item.ContaId).HasColumnName("conta_id");
            vinculo.Property(item => item.Conexao).HasColumnName("conexao");
            vinculo.Property(item => item.Credito).HasColumnName("credito");
            vinculo.Property(item => item.FinalNormalizado).HasColumnName("final_normalizado");
            vinculo.Property(item => item.Vinculado).HasColumnName("vinculado");
            vinculo.Property(item => item.ResponsavelId).HasColumnName("responsavel_id");
            vinculo.Property(item => item.Versao).HasColumnName("versao");
            vinculo.HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId).OnDelete(DeleteBehavior.Restrict);
            vinculo.HasOne<ResponsavelPersistido>().WithMany()
                .HasForeignKey(item => new { item.ContaId, item.ResponsavelId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelo.Entity<LimitesPersistidos>(limites =>
        {
            limites.ToTable("limites_do_responsavel").HasKey(item => new { item.ContaId, item.ResponsavelId });
            limites.Property(item => item.ContaId).HasColumnName("conta_id");
            limites.Property(item => item.ResponsavelId).HasColumnName("responsavel_id");
            limites.Property(item => item.ParceladosCentavos).HasColumnName("parcelados_centavos");
            limites.Property(item => item.ComprasDoMesCentavos).HasColumnName("compras_do_mes_centavos");
            limites.Property(item => item.Versao).HasColumnName("versao");
            limites.HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId).OnDelete(DeleteBehavior.Restrict);
        });
        modelo.Entity<CicloPersistido>().Property(item => item.UltimaLeituraUtil).HasColumnName("ultima_leitura_util");
        modelo.Entity<CicloPersistido>().Property(item => item.UltimaLeituraConfirmada).HasColumnName("ultima_leitura_confirmada");
        modelo.Entity<AcessoPersistido>(acesso =>
        {
            acesso.ToTable("acessos_do_responsavel").HasKey(item => item.Id);
            acesso.Property(item => item.Id).HasColumnName("id");
            acesso.Property(item => item.ContaId).HasColumnName("conta_id");
            acesso.Property(item => item.ResponsavelId).HasColumnName("responsavel_id");
            acesso.Property(item => item.Email).HasColumnName("email");
            acesso.Property(item => item.Sub).HasColumnName("sub");
            acesso.Property(item => item.Versao).HasColumnName("versao");
            acesso.HasIndex(item => new { item.ContaId, item.ResponsavelId, item.Email }).IsUnique();
            acesso.HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId).OnDelete(DeleteBehavior.Restrict);
        });
        modelo.Entity<EntradaPersistida>(entrada =>
        {
            entrada.ToTable("contas_que_entraram").HasKey(item => item.Id);
            entrada.Property(item => item.Id).HasColumnName("id");
            entrada.Property(item => item.ContaId).HasColumnName("conta_id");
            entrada.Property(item => item.Sub).HasColumnName("sub");
            entrada.Property(item => item.Email).HasColumnName("email");
            entrada.HasIndex(item => new { item.ContaId, item.Sub }).IsUnique();
            entrada.HasIndex(item => new { item.ContaId, item.Email }).IsUnique();
            entrada.HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId).OnDelete(DeleteBehavior.Restrict);
        });
        modelo.Entity<SessaoPersistida>().ToTable("sessoes").HasKey(item => item.Chave);
        modelo.Entity<SessaoPersistida>().HasIndex(item => item.ExpiraEm);
        modelo.Entity<CicloPersistido>().HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId);
        modelo.Entity<CobrancaPersistida>().HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId);
        modelo.Entity<OrigemPersistida>().HasOne<ContaPersistida>().WithMany().HasForeignKey(item => item.ContaId);
    }
}

internal sealed class ContaPersistida
{
    public Guid Id { get; set; }
    public DateTimeOffset? UltimaLeituraUtil { get; set; }
    public DateTimeOffset? UltimaTentativa { get; set; }
    public bool HouveDadosNaTentativa { get; set; }
}

internal sealed class CicloPersistido
{
    public Guid Id { get; set; }
    public Guid ContaId { get; set; }
    public string Conexao { get; set; } = "";
    public string Credito { get; set; } = "";
    public string Instituicao { get; set; } = "";
    public string? Final { get; set; }
    public string? Bandeira { get; set; }
    public string Mes { get; set; } = "";
    public DateOnly? Vencimento { get; set; }
    public bool Aberto { get; set; } = true;
    public bool DadosConfirmados { get; set; }
    /// <summary>Em milissegundos UTC. Avança quando a tentativa traz cobranças do cartão ou confirma a fatura vazia.</summary>
    public long? UltimaLeituraUtil { get; set; }
    /// <summary>Em milissegundos UTC. Avança quando a tentativa traz o ciclo e a origem responde por completo.</summary>
    public long? UltimaLeituraConfirmada { get; set; }

    public CicloBancario ParaDominio() =>
        new(Conexao, Credito, Instituicao, Final, Bandeira, Mes, Vencimento, Aberto, DadosConfirmados,
            Instante(UltimaLeituraUtil), Instante(UltimaLeituraConfirmada));

    private static DateTimeOffset? Instante(long? milissegundos) =>
        milissegundos is { } valor ? DateTimeOffset.FromUnixTimeMilliseconds(valor) : null;
}

/// <summary>Uma fatura que o banco fechou. A referência é o <c>billId</c> que as cobranças dela trazem.</summary>
internal sealed class FaturaFechadaPersistida
{
    public Guid ContaId { get; set; }
    public string Conexao { get; set; } = "";
    public string Credito { get; set; } = "";
    public string Referencia { get; set; } = "";
    public DateOnly Vencimento { get; set; }
    public DateOnly? Fechamento { get; set; }
    /// <summary>Nulo quando o banco não informa o total em reais.</summary>
    public long? TotalCentavos { get; set; }

    public FaturaFechada ParaDominio() => new(Conexao, Credito, Referencia, Vencimento, Fechamento, TotalCentavos);
}

internal sealed class VinculoPersistido
{
    public Guid ContaId { get; set; }
    public string Conexao { get; set; } = "";
    public string Credito { get; set; } = "";
    public string FinalNormalizado { get; set; } = "";
    public bool Vinculado { get; set; }
    /// <summary>Em um cartão vinculado, nulo indica Você, como na atribuição.</summary>
    public Guid? ResponsavelId { get; set; }
    public int Versao { get; set; }

    public VinculoDoCartao ParaDominio() => new(Vinculado ? ResponsavelId ?? Responsavel.Voce.Id : null, Versao);
}

internal sealed class LimitesPersistidos
{
    public Guid ContaId { get; set; }
    /// <summary>Você também tem uma linha, com o identificador fixo.</summary>
    public Guid ResponsavelId { get; set; }
    public long? ParceladosCentavos { get; set; }
    public long? ComprasDoMesCentavos { get; set; }
    public int Versao { get; set; }

    public LimitesDoResponsavel ParaDominio() => new(ParceladosCentavos, ComprasDoMesCentavos, Versao);
}

internal static class DesfechoDoAjuste
{
    public const string Desfeito = "desfeito";
    public const string Substituido = "substituido";
    /// <summary>A ADM tirou um gasto de Pix e outros da lista. O registro continua para poder voltar.</summary>
    public const string Removido = "removido";
    /// <summary>Um mês posterior que saiu porque a ADM encerrou a repetição em um mês anterior a ele.</summary>
    public const string Encerrado = "encerrado";
    /// <summary>A compra de uma parcela calculada deixou de permitir o cálculo. Ela volta se a compra voltar a permitir.</summary>
    public const string Suspensa = "suspensa";
    /// <summary>O total do banco provou que a parcela calculada não foi cobrada, ou a compra ficou sem confirmação.</summary>
    public const string Descartada = "descartada";
}

internal sealed class CobrancaPersistida
{
    public Guid Id { get; set; }
    public Guid ContaId { get; set; }
    public string Conexao { get; set; } = "";
    public string Credito { get; set; } = "";
    public string Referencia { get; set; } = "";
    public string? IdentificadorInstituicao { get; set; }
    public string? Final { get; set; }
    public string? Bandeira { get; set; }
    public string Descricao { get; set; } = "";
    public DateOnly Data { get; set; }
    public DateOnly? DataCompra { get; set; }
    public TimeOnly? HoraCompra { get; set; }
    public long Centavos { get; set; }
    public Natureza Natureza { get; set; }
    /// <summary>O mês que <see cref="MesDaFatura"/> decidiu, sem considerar a resposta da pessoa.</summary>
    public string? Mes { get; set; }
    public string? FaturaOficial { get; set; }
    /// <summary>O dia em que o banco lançou a cobrança na fatura.</summary>
    public DateOnly? Lancamento { get; set; }
    /// <summary>A previsão do banco, no formato <c>2027-01</c>.</summary>
    public string? MesPrevisto { get; set; }
    public int? Parcela { get; set; }
    public int? TotalParcelas { get; set; }
    public string? DescricaoOrigem { get; set; }
    public string? MotivoPendente { get; set; }
    /// <summary>Criado no Finny, e não pelo banco: um ajuste de estorno ou um gasto fora do cartão.</summary>
    public bool Manual { get; set; }
    public bool ForaDoCartao { get; set; }
    public Guid? RecorrenciaId { get; set; }
    /// <summary>O mês que este gasto ocupa na recorrência, como <c>2026-12</c>.</summary>
    public string? RecorrenciaMes { get; set; }
    public string? Desfecho { get; set; }
    public Guid? CreditoSubstitutoId { get; set; }
    /// <summary>Uma parcela que o banco ainda não enviou. Quando ele a envia, a mesma linha deixa de ser calculada.</summary>
    public bool Calculada { get; set; }
    /// <summary>A compra da parcela calculada, em <see cref="CompraParcelada.Texto"/>.</summary>
    public string? CompraChave { get; set; }
    /// <summary>O vencimento sobre o qual a pessoa respondeu. A resposta só vale enquanto o banco não informa a fatura.</summary>
    public string? RespostaMes { get; set; }
    public bool RespostaDaFatura { get; set; }

    public Ocorrencia ParaDominio()
    {
        var resposta = Resposta();
        var (mes, motivo) = MesDaFatura.ComResposta(Mes, MotivoPendente, resposta);
        return new(Id, new(
            Conexao, Credito, Referencia, IdentificadorInstituicao, Final, Bandeira, Descricao, Data,
            Centavos, Natureza, mes, FaturaOficial, Parcela, TotalParcelas, DescricaoOrigem, DataCompra, Lancamento, MesPrevisto, HoraCompra),
            motivo, Manual) { Resposta = resposta, ForaDoCartao = ForaDoCartao, RecorrenciaId = RecorrenciaId, Calculada = Calculada };
    }

    private RespostaDoVencimento? Resposta() =>
        FaturaOficial is null && MotivoPendente != "identidade" && RespostaMes is { } mes ? new(mes, RespostaDaFatura) : null;
}

internal sealed class ReferenciaAlternativa
{
    public Guid ContaId { get; set; }
    public string Conexao { get; set; } = "";
    public string Referencia { get; set; } = "";
    public Guid LancamentoId { get; set; }
}

internal sealed class ResponsavelPersistido
{
    public Guid ContaId { get; set; }
    public Guid Id { get; set; }
    public string Nome { get; set; } = "";
    public string NomeNormalizado { get; set; } = "";
}

internal sealed class AtribuicaoPersistida
{
    public Guid ContaId { get; set; }
    public Guid LancamentoId { get; set; }
    /// <summary>Nulo indica Você, que não tem cadastro.</summary>
    public Guid? ResponsavelId { get; set; }
    public int Versao { get; set; }

    public bool OcultaDoTotal { get; set; }

    /// <summary>A ADM escolheu a pessoa deste estorno ou encargo.</summary>
    public bool Propria { get; set; }

    public Atribuicao ParaDominio() => new(ResponsavelId ?? Responsavel.Voce.Id, Versao, Propria);
}

internal sealed class DivisaoPersistida
{
    public Guid ContaId { get; set; }
    public Guid LancamentoId { get; set; }
    /// <summary>Nulo indica Você, como na atribuição.</summary>
    public Guid? PrimeiroResponsavelId { get; set; }
    public Guid? SegundoResponsavelId { get; set; }
    public long PrimeiraParteCentavos { get; set; }
    public long SegundaParteCentavos { get; set; }

    public Divisao ParaDominio() => new(PrimeiroResponsavelId ?? Responsavel.Voce.Id,
        SegundoResponsavelId ?? Responsavel.Voce.Id, PrimeiraParteCentavos, SegundaParteCentavos);
}

internal sealed class RecorrenciaPersistida
{
    public Guid ContaId { get; set; }
    public Guid Id { get; set; }
    public string Descricao { get; set; } = "";
    public long Centavos { get; set; }
    public DateOnly PrimeiraData { get; set; }
    public string Frequencia { get; set; } = "";
    /// <summary>Nulo enquanto o gasto se repete.</summary>
    public string? UltimoMes { get; set; }
    /// <summary>Nulo indica Você, como na atribuição.</summary>
    public Guid? ResponsavelId { get; set; }
    public Guid? PrimeiroResponsavelId { get; set; }
    public Guid? SegundoResponsavelId { get; set; }
    /// <summary>As partes ficam nulas quando os próximos meses nascem inteiros.</summary>
    public long? PrimeiraParteCentavos { get; set; }
    public long? SegundaParteCentavos { get; set; }

    public Recorrencia ParaDominio(IEnumerable<string> mesesGravados) =>
        new(Id, Descricao, Centavos, PrimeiraData, Frequencia, Proximos(), UltimoMes, mesesGravados.ToHashSet())
        { VersaoDosProximos = VersaoDosProximos };

    public int VersaoDosProximos { get; set; }

    public EstadoDaParcela Proximos() => new(ResponsavelId ?? Responsavel.Voce.Id,
        PrimeiraParteCentavos is { } primeira && SegundaParteCentavos is { } segunda
            ? new(PrimeiroResponsavelId ?? Responsavel.Voce.Id, SegundoResponsavelId ?? Responsavel.Voce.Id, primeira, segunda) : null);
}

/// <summary>
/// A última edição de Este e os próximos feita neste gasto, com o que o aviso restaura. Ela só é aceita com o gasto
/// inteiro, por isso basta o responsável anterior dele.
/// </summary>
internal sealed class EdicaoDaRecorrenciaPersistida
{
    public Guid ContaId { get; set; }
    public Guid LancamentoId { get; set; }
    public int VersaoConfirmada { get; set; }
    /// <summary>Nulo indica Você, como na atribuição.</summary>
    public Guid? ResponsavelAnteriorId { get; set; }
    public Guid? ProximosResponsavelId { get; set; }
    public Guid? ProximosPrimeiroId { get; set; }
    public Guid? ProximosSegundoId { get; set; }
    public long? ProximosPrimeiraParte { get; set; }
    public long? ProximosSegundaParte { get; set; }

    public EstadoDaParcela ProximosAnteriores() => new(ProximosResponsavelId ?? Responsavel.Voce.Id,
        ProximosPrimeiraParte is { } primeira && ProximosSegundaParte is { } segunda
            ? new(ProximosPrimeiroId ?? Responsavel.Voce.Id, ProximosSegundoId ?? Responsavel.Voce.Id, primeira, segunda) : null);
}

internal sealed class TipoPersistido
{
    public Guid ContaId { get; set; }
    public Guid LancamentoId { get; set; }
    public string Tipo { get; set; } = "";
    public int Versao { get; set; }

    public ClassificacaoDaCompra ParaDominio() => new(Tipo, Versao);
}

internal static class EstadoDaOperacao
{
    public const string Confirmada = "confirmada";
    public const string Desfeita = "desfeita";
}

/// <summary>Uma edição de todas as parcelas. O pedido permite reconhecer uma repetição.</summary>
internal sealed class OperacaoDeParcelasPersistida
{
    public Guid ContaId { get; set; }
    public Guid OperacaoId { get; set; }
    public string Acao { get; set; } = "";
    public Guid AncoraId { get; set; }
    public string Pedido { get; set; } = "";
    public string Estado { get; set; } = "";
}

/// <summary>Uma parcela alterada pela operação, com o estado que ela tinha antes.</summary>
internal sealed class AlvoDeParcelasPersistido
{
    public Guid ContaId { get; set; }
    public Guid OperacaoId { get; set; }
    public Guid LancamentoId { get; set; }
    public string Mes { get; set; } = "";
    public long Centavos { get; set; }
    public int VersaoConfirmada { get; set; }
    /// <summary>Nulo indica Você, como na atribuição.</summary>
    public Guid? ResponsavelAnteriorId { get; set; }
    public Guid? PrimeiroAnteriorId { get; set; }
    public Guid? SegundoAnteriorId { get; set; }
    /// <summary>As partes ficam nulas quando a parcela estava inteira.</summary>
    public long? PrimeiraParteAnterior { get; set; }
    public long? SegundaParteAnterior { get; set; }

    public EstadoDaParcela EstadoAnterior() => new(ResponsavelAnteriorId ?? Responsavel.Voce.Id,
        PrimeiraParteAnterior is { } primeira && SegundaParteAnterior is { } segunda
            ? new(PrimeiroAnteriorId ?? Responsavel.Voce.Id, SegundoAnteriorId ?? Responsavel.Voce.Id, primeira, segunda) : null);
}

internal sealed class OrigemPersistida
{
    public Guid Id { get; set; }
    public Guid ContaId { get; set; }
    public string Conexao { get; set; } = "";
    public string? Credito { get; set; }
    public string Nome { get; set; } = "";
    public bool Completa { get; set; }
    public string? Motivo { get; set; }

    public CoberturaBancaria ParaDominio() => new(Conexao, Credito, Nome, Completa, Motivo);
}
