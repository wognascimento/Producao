using System;
namespace Producao.Views.ControleDanos;

public sealed class Dano
{
    public int item { get; set; }
    public string? versao { get; set; }
    public string? sigla { get; set; }
    public int? codcompleadicional { get; set; }
    public DateTime? data_dano { get; set; }
    public double? quantidade { get; set; }
    public string? ocorrencia { get; set; }
    public double? porcentagem_perda { get; set; }
    public string? numero_foto { get; set; }
    public string? obs { get; set; }
    public string? planilha { get; set; }
    public string? descricao { get; set; }
    public string? descricao_adicional { get; set; }
    public string? complementoadicional { get; set; }
    public string? unidade { get; set; }
    public double? custo { get; set; }
    public double? prejuizo_manual { get; set; }
    public double? custo_prejuizo
    {
        get => prejuizo_manual ?? quantidade * custo * porcentagem_perda;
        set => prejuizo_manual = value;
    }
    public double? perda_percentual
    {
        get => porcentagem_perda * 100;
        set => porcentagem_perda = value / 100;
    }
    public Dano Copiar() => (Dano)MemberwiseClone();
    public void RestaurarEdicao(Dano original)
    {
        quantidade = original.quantidade;
        ocorrencia = original.ocorrencia;
        porcentagem_perda = original.porcentagem_perda;
        prejuizo_manual = original.prejuizo_manual;
        numero_foto = original.numero_foto;
        obs = original.obs;
    }
}
public sealed class ProdutoDano
{
    public int codcompladicional { get; set; }
    public string? planilha { get; set; }
    public string? descricao { get; set; }
    public string? descricao_adicional { get; set; }
    public string? complementoadicional { get; set; }
    public string? unidade { get; set; }
    public double? custo { get; set; }
}

