using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Producao.Views.ControleDanos;

public partial class ControleDanosView : UserControl
{
    private readonly DanosRepository repository = new();
    private List<ProdutoDano> produtos = new();
    private Dano? editando;
    private bool ocupado;
    private bool carregado;
    private readonly Dictionary<Dano, Dano> originais = new();

    private void OnGridBeginningEdit(object sender, Telerik.Windows.Controls.GridViewBeginningEditRoutedEventArgs e)
    {
        if (ocupado) { e.Cancel = true; return; }
        if (grid.CurrentItem is Dano d && !originais.ContainsKey(d))
            originais[d] = d.Copiar();
    }

    private void OnGridRowValidating(object sender, Telerik.Windows.Controls.GridViewRowValidatingEventArgs e)
    {
        if (e.Row?.Item is not Dano d) return;
        try { DanosRepository.Validar(d); }
        catch (InvalidOperationException ex)
        {
            e.IsValid = false;
            e.ValidationResults.Add(new Telerik.Windows.Controls.GridViewCellValidationResult
            {
                PropertyName = nameof(Dano.quantidade), ErrorMessage = ex.Message
            });
        }
    }

    private async void OnGridRowEditEnded(object sender, Telerik.Windows.Controls.GridViewRowEditEndedEventArgs e)
    {
        if (e.Row?.Item is not Dano d) return;
        if (e.EditAction == Telerik.Windows.Controls.GridView.GridViewEditAction.Cancel)
        {
            if (originais.Remove(d, out var anterior)) d.RestaurarEdicao(anterior);
            return;
        }
        if (ocupado) return;
        await Executar(async () =>
        {
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            try
            {
                await repository.SalvarEdicaoGrid(d);
                status.Text = $"Registro {d.item} atualizado.";
            }
            catch
            {
                if (originais.TryGetValue(d, out var anterior)) d.RestaurarEdicao(anterior);
                throw;
            }
            finally
            {
                originais.Remove(d);
                grid.Items.Refresh();
            }
        });
    }

    public ControleDanosView() { InitializeComponent(); }

    private async Task Executar(Func<Task> action)
    {
        if (ocupado) return;
        ocupado = true;
        formulario.IsEnabled = false;
        grid.IsBusy = true;
        try { await action(); }
        catch (Exception ex) { ErrorDialog.Show(ex, "Controle de Danos"); }
        finally { ocupado = false; formulario.IsEnabled = true; grid.IsBusy = false; }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (carregado) return;
        await Executar(async () =>
        {
            sigla.ItemsSource = await repository.Siglas();
            produtos = await repository.Produtos();
            planilha.ItemsSource = produtos.Select(p => p.planilha).Where(p => p != null).Distinct().OrderBy(p => p).ToList();
            await Atualizar();
            Limpar();
            carregado = true;
        });
    }

    private void OnPlanilha(object sender, SelectionChangedEventArgs e)
    {
        descricao.SelectedItem = null;
        descricao.ItemsSource = produtos.Where(p => p.planilha == planilha.SelectedItem as string)
            .Select(p => p.descricao).Distinct().OrderBy(p => p).ToList();
        adicional.SelectedItem = null;
        adicional.ItemsSource = null;
        complemento.SelectedItem = null;
        complemento.ItemsSource = null;
    }
    private void OnDescricao(object sender, SelectionChangedEventArgs e)
    {
        adicional.SelectedItem = null;
        adicional.ItemsSource = produtos.Where(p => p.planilha == planilha.SelectedItem as string && p.descricao == descricao.SelectedItem as string)
            .Select(p => p.descricao_adicional).Distinct().OrderBy(p => p).ToList();
        complemento.SelectedItem = null;
        complemento.ItemsSource = null;
    }
    private void OnAdicional(object sender, SelectionChangedEventArgs e)
    {
        complemento.SelectedItem = null;
        complemento.ItemsSource = produtos.Where(p => p.planilha == planilha.SelectedItem as string
            && p.descricao == descricao.SelectedItem as string && p.descricao_adicional == adicional.SelectedItem as string).ToList();
    }

    private void Limpar()
    {
        editando = null;
        data.SelectedDate = DateTime.Today;
        sigla.SelectedItem = null; sigla.Text = "";
        planilha.SelectedItem = null; planilha.Text = "";
        descricao.SelectedItem = null; descricao.Text = "";
        adicional.SelectedItem = null; adicional.Text = "";
        complemento.SelectedItem = null; complemento.Text = "";
        quantidade.Value = null;
        perda.Value = null;
        ocorrencia.Clear(); foto.Clear(); obs.Clear();
        salvar.Content = "Gravar";
        status.Text = "Novo registro";
    }
    private void OnLocalizarProduto(object sender, RoutedEventArgs e)
    {
        if (ocupado) return;
        try
        {
            var busca = new CadastroProduto.LocalizaProduto();
            var janela = new Window
            {
                Title = "Localizar produto",
                Content = busca,
                Owner = Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 900,
                Height = 600,
                ShowInTaskbar = false
            };
            janela.ShowDialog();
            var selecionado = ((CadastroProduto.LocalizaProdutoViewModel)busca.DataContext).Descricao;
            if (selecionado == null) return;
            var produto = produtos.FirstOrDefault(p => p.codcompladicional == selecionado.codcompladicional);
            if (produto == null)
                throw new InvalidOperationException("Produto nao encontrado na lista carregada. Reabra o Controle de Danos para atualizar os produtos.");
            planilha.SelectedItem = produto.planilha;
            descricao.SelectedItem = produto.descricao;
            adicional.SelectedItem = produto.descricao_adicional;
            complemento.SelectedItem = produto;
        }
        catch (Exception ex) { ErrorDialog.Show(ex, "Localizar produto"); }
    }
    private bool ConfirmarDescartar()
    {
        if (editando == null && sigla.SelectedItem == null && complemento.SelectedItem == null
            && quantidade.Value == null && string.IsNullOrEmpty(ocorrencia.Text) && string.IsNullOrEmpty(obs.Text) && string.IsNullOrEmpty(foto.Text))
            return true;
        return MessageBox.Show(Window.GetWindow(this), "Descartar os dados do formulario?", "Controle de Danos",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }
    private void OnNovo(object sender, RoutedEventArgs e)
    {
        if (!ocupado && ConfirmarDescartar()) Limpar();
    }
    private void OnEditar(object sender, RoutedEventArgs e)
    {
        if (ocupado || grid.SelectedItem is not Dano d || !ConfirmarDescartar()) return;
        var p = produtos.FirstOrDefault(p => p.codcompladicional == d.codcompleadicional);
        if (p == null)
        {
            MessageBox.Show("Produto nao localizado na origem de descricoes. Confira o cadastro antes de editar.");
            return;
        }
        editando = d;
        data.SelectedDate = d.data_dano;
        if (sigla.ItemsSource is List<string> siglas && d.sigla != null && !siglas.Contains(d.sigla))
            sigla.ItemsSource = siglas.Append(d.sigla).OrderBy(s => s).ToList();
        sigla.SelectedItem = d.sigla;
        planilha.SelectedItem = p.planilha;
        descricao.SelectedItem = p.descricao;
        adicional.SelectedItem = p.descricao_adicional;
        complemento.SelectedItem = p;
        quantidade.Value = d.quantidade;
        perda.Value = d.porcentagem_perda * 100;
        ocorrencia.Text = d.ocorrencia ?? "";
        foto.Text = d.numero_foto ?? "";
        obs.Text = d.obs ?? "";
        salvar.Content = "Salvar alteracoes";
        status.Text = $"Editando registro {d.item}";
    }
    private async Task Atualizar()
    {
        grid.ItemsSource = await repository.Listar();
    }
    private async void OnAtualizar(object sender, RoutedEventArgs e) => await Executar(Atualizar);
    private async void OnFotos(object sender, RoutedEventArgs e)
    {
        await Executar(async () =>
        {
            var banco = DataBaseSettings.Instance.Database?.Trim();
            if (banco?.Length != 4 || !int.TryParse(banco, out var ano) || ano < 1900 || ano > 9999)
                throw new InvalidOperationException("Configure o banco de dados com o ano de quatro digitos para abrir as fotos.");
            var cliente = (sigla.SelectedItem as string ?? (grid.SelectedItem as Dano)?.sigla)?.Trim();
            if (string.IsNullOrWhiteSpace(cliente))
                throw new InvalidOperationException("Selecione uma sigla no formulario ou um registro no historico.");
            if (cliente is "." or ".." || cliente.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || cliente.EndsWith("."))
                throw new InvalidOperationException("A sigla possui caracteres invalidos para uma pasta.");

            var sufixo = (ano % 100).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            var raiz = $@"\\192.168.0.4\anual\{ano}\PRO_{sufixo}\PCP_PRO_{sufixo}\MOMADES_{sufixo}\RELATORIO_DANOS_{sufixo}";
            var pasta = Path.Combine(raiz, cliente);
            await Task.Run(() =>
            {
                if (!Directory.Exists(raiz))
                    throw new DirectoryNotFoundException($"Pasta de danos indisponivel ou sem permissao de acesso: {raiz}");
                Directory.CreateDirectory(pasta);
            });
            Process.Start(new ProcessStartInfo(pasta) { UseShellExecute = true });
        });
    }
    private async void OnSalvar(object sender, RoutedEventArgs e)
    {
        await Executar(async () =>
        {
            var d = new Dano
            {
                item = editando?.item ?? 0,
                versao = editando?.versao,
                sigla = sigla.SelectedItem as string,
                codcompleadicional = (complemento.SelectedItem as ProdutoDano)?.codcompladicional,
                data_dano = data.SelectedDate?.Date,
                quantidade = quantidade.Value,
                porcentagem_perda = perda.Value / 100,
                ocorrencia = ocorrencia.Text,
                numero_foto = foto.Text,
                obs = obs.Text
            };
            await repository.Salvar(d);
            Limpar();
            status.Text = $"Registro {d.item} gravado.";
            // A gravacao ja terminou: falha ao recarregar nao deve permitir repetir o INSERT.
            try { await Atualizar(); }
            catch (Exception ex) { ErrorDialog.Show(ex, "Registro gravado. Nao foi possivel atualizar a lista."); }
        });
    }
}

