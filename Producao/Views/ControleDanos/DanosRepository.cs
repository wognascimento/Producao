using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Npgsql;

namespace Producao.Views.ControleDanos;

internal sealed class DanosRepository
{
    private static NpgsqlConnection Conectar() => new(DataBaseSettings.Instance.ConnectionString);
    public async Task<List<string>> Siglas()
    {
        using var db = Conectar();
        return (await db.QueryAsync<string>("SELECT DISTINCT sigla_serv FROM producao.t_aprovados WHERE sigla_serv IS NOT NULL ORDER BY sigla_serv")).ToList();
    }
    public async Task<List<ProdutoDano>> Produtos()
    {
        using var db = Conectar();
        return (await db.QueryAsync<ProdutoDano>("SELECT codcompladicional, planilha, descricao, descricao_adicional, complementoadicional, unidade, custo FROM producao.qry3descricoes ORDER BY planilha, descricao, descricao_adicional, complementoadicional")).ToList();
    }
    public async Task<List<Dano>> Listar()
    {
        using var db = Conectar();
        return (await db.QueryAsync<Dano>("""
            SELECT d.item, d.xmin::text AS versao, d.sigla, d.codcompleadicional,
                   d.data_dano, d.quantidade, d.ocorrencia, d.porcentagem_perda, d.numero_foto, d.obs, d.custo_prejuizo AS prejuizo_manual,
                   p.planilha, p.descricao, p.descricao_adicional, p.complementoadicional, p.unidade, p.custo
            FROM projetos.tbl_danos d
            LEFT JOIN producao.qry3descricoes p ON p.codcompladicional = d.codcompleadicional
            ORDER BY d.data_dano DESC NULLS LAST, d.item DESC
            """)).ToList();
    }
    public static void Validar(Dano d)
    {
        if (string.IsNullOrWhiteSpace(d.sigla) || d.codcompleadicional is null or <= 0 || d.data_dano == null)
            throw new InvalidOperationException("Informe data, sigla e produto.");
        if (d.quantidade is not double q || !double.IsFinite(q) || q <= 0)
            throw new InvalidOperationException("Informe uma quantidade maior que zero.");
        if (d.porcentagem_perda is double p && (!double.IsFinite(p) || p < 0 || p > 1))
            throw new InvalidOperationException("A perda deve estar entre 0 e 100%.");
        if (d.custo_prejuizo is double prejuizo && (!double.IsFinite(prejuizo) || prejuizo < 0))
            throw new InvalidOperationException("O prejuizo deve ser um valor nao negativo e finito.");
    }
    public async Task SalvarEdicaoGrid(Dano d)
    {
        Validar(d);
        using var db = Conectar();
        var versao = await db.QuerySingleOrDefaultAsync<string>("""
            UPDATE projetos.tbl_danos
            SET quantidade=@quantidade, ocorrencia=@ocorrencia, porcentagem_perda=@porcentagem_perda,
                custo_prejuizo=@prejuizo_manual, numero_foto=@numero_foto, obs=@obs
            WHERE item=@item AND xmin::text=@versao
            RETURNING xmin::text
            """, d);
        if (versao == null)
            throw new InvalidOperationException("Registro alterado ou removido em outra estacao. Atualize a lista antes de editar novamente.");
        d.versao = versao;
    }
    public async Task Salvar(Dano d)
    {
        Validar(d);
        using var db = Conectar();
        if (d.item == 0)
        {
            d.item = await db.ExecuteScalarAsync<int>("""
                INSERT INTO projetos.tbl_danos
                    (sigla, codcompleadicional, data_dano, quantidade, ocorrencia, porcentagem_perda, numero_foto, obs)
                VALUES (@sigla, @codcompleadicional, @data_dano, @quantidade, @ocorrencia, @porcentagem_perda, @numero_foto, @obs)
                RETURNING item
                """, d);
        }
        else
        {
            var count = await db.ExecuteAsync("""
                UPDATE projetos.tbl_danos SET sigla=@sigla, codcompleadicional=@codcompleadicional,
                    data_dano=@data_dano, quantidade=@quantidade, ocorrencia=@ocorrencia,
                    porcentagem_perda=@porcentagem_perda, numero_foto=@numero_foto, obs=@obs
                WHERE item=@item AND xmin::text=@versao
                """, d);
            if (count != 1)
                throw new InvalidOperationException("Registro alterado por outra pessoa ou removido. Atualize e selecione novamente.");
        }
    }
}

