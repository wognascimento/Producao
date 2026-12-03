using Dapper;
using Npgsql;
using Producao.Views.PopUp;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Telerik.Windows.Controls;
using Telerik.Windows.Controls.GridView;

namespace Producao.Views.CadastroProduto
{
    /// <summary>
    /// Interação lógica para ViewCadastroProduto.xam
    /// </summary>
    public partial class ViewCadastroProduto : UserControl
    {
        private int _consultaPlanilha;
        private bool _gravandoProduto;
        private readonly System.Collections.Generic.HashSet<ProdutoModel> _inativosEmGravacao = new();

        public ViewCadastroProduto()
        {
            DataContext = new CadastroProdutoViewModel();
            InitializeComponent();
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                ((MainWindow)Application.Current.MainWindow).PbLoading.Visibility = Visibility.Visible;
                Application.Current.Dispatcher.Invoke(() => { Mouse.OverrideCursor = Cursors.Wait; });
                CadastroProdutoViewModel vm = (CadastroProdutoViewModel)DataContext;
                vm.Planilhas = await vm.GetPlanilhasAsync();
                vm.ClasseSolicitCompras = await vm.GetClassSolicitComprasAsync();
                vm.FamiliaProds = await vm.GetFamiliaProdsAsync();
                ((MainWindow)Application.Current.MainWindow).PbLoading.Visibility = Visibility.Hidden;
                Application.Current.Dispatcher.Invoke(() => { Mouse.OverrideCursor = null; });
            }
            catch (Exception ex)
            {
                Producao.ErrorDialog.Show(ex, "Erro");
                ((MainWindow)Application.Current.MainWindow).PbLoading.Visibility = Visibility.Hidden;
                Application.Current.Dispatcher.Invoke(() => { Mouse.OverrideCursor = null; });
            }
        }

        private async void OnPlanilhaSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var consulta = ++_consultaPlanilha;
            try
            {
                ((MainWindow)Application.Current.MainWindow).PbLoading.Visibility = Visibility.Visible;
                Application.Current.Dispatcher.Invoke(() => { Mouse.OverrideCursor = Cursors.Wait; });
                CadastroProdutoViewModel vm = (CadastroProdutoViewModel)DataContext;
                //if (!dbClick)
                var produtos = await vm.GetProdutosAsync(vm.Planilha?.planilha);
                if (consulta != _consultaPlanilha)
                    return;
                vm.Produtos = produtos;
                ((MainWindow)Application.Current.MainWindow).PbLoading.Visibility = Visibility.Hidden;
                Application.Current.Dispatcher.Invoke(() => { Mouse.OverrideCursor = null; });
            }
            catch (Exception ex)
            {
                Producao.ErrorDialog.Show(ex, "Erro");
                ((MainWindow)Application.Current.MainWindow).PbLoading.Visibility = Visibility.Hidden;
                Application.Current.Dispatcher.Invoke(() => { Mouse.OverrideCursor = null; });
            }
        }

        private void OnAddingNewDataItem(object sender, GridViewAddingNewEventArgs e)
        {
            CadastroProdutoViewModel vm = (CadastroProdutoViewModel)DataContext;
            if (_gravandoProduto || string.IsNullOrWhiteSpace(vm.Planilha?.planilha))
            {
                e.Cancel = true;
                RadWindow.Alert("Selecione uma PLANILHA antes de incluir produtos.");
                return;
            }
            e.NewObject = new ProdutoModel();
            if (e.NewObject is ProdutoModel produto)
            {
                produto.planilha = vm.Planilha?.planilha;
                produto.inativo = "0";
            }
        }

        private async void OnInativoClick(object sender, RoutedEventArgs e)
        {
            if (sender is not CheckBox { DataContext: ProdutoModel produto } ||
                produto.codigo is null or 0)
            {
                return;
            }

            var vm = (CadastroProdutoViewModel)DataContext;
            if (!_inativosEmGravacao.Add(produto))
                return;
            var checkbox = (CheckBox)sender;
            var anterior = checkbox.IsChecked == true ? "0" : "-1";
            var usuarioAnterior = produto.alterado_por;
            var dataAnterior = produto.data_altera;
            checkbox.IsEnabled = false;
            try
            {
                produto.inativo = NormalizarInativo(produto.inativo);
                produto.alterado_por = global::Producao.DataBaseSettings.Instance.Username;
                produto.data_altera = DateTime.Now;
                await vm.UpdateInativoAsync(produto);
            }
            catch (Exception ex)
            {
                produto.inativo = anterior;
                produto.alterado_por = usuarioAnterior;
                produto.data_altera = dataAnterior;
                checkbox.IsChecked = anterior == "-1";
                Producao.ErrorDialog.Show(ex, "Erro ao alterar INATIVO");
            }
            finally
            {
                checkbox.IsEnabled = true;
                _inativosEmGravacao.Remove(produto);
            }
        }

        private void OnBeginningEdit(object sender, GridViewBeginningEditRoutedEventArgs e)
        {
            if (_gravandoProduto || _inativosEmGravacao.Count > 0) e.Cancel = true;
        }

        private async void OnRowEditEnded(object sender, GridViewRowEditEndedEventArgs e)
        {
            if (e.EditAction == GridViewEditAction.Cancel ||
                _gravandoProduto || e.Row?.Item is not ProdutoModel data) return;

            var vm = (CadastroProdutoViewModel)DataContext;
            var auditoria = (data.cadastrado_por, data.datacadastro, data.alterado_por, data.data_altera);
            _gravandoProduto = true;
            cbPlanilha.IsEnabled = false;
            produtos.IsHitTestVisible = false;
            try
            {
                // Aguarda o grid concluir a edicao antes de atualizar sua visualizacao.
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                Mouse.OverrideCursor = Cursors.Wait;
                data.inativo = NormalizarInativo(data.inativo);
                var novo = data.codigo is null or 0;
                data.cadastrado_por = novo ? DataBaseSettings.Instance.Username : data.cadastrado_por;
                data.datacadastro = novo ? DateTime.Now : data.datacadastro;
                data.alterado_por = novo ? null : DataBaseSettings.Instance.Username;
                data.data_altera = novo ? null : DateTime.Now;
                await vm.SaveAsync(data);
                produtos.Items.Refresh();
            }
            catch (Exception ex)
            {
                (data.cadastrado_por, data.datacadastro, data.alterado_por, data.data_altera) = auditoria;
                Producao.ErrorDialog.Show(ex, "Produto nao gravado. Dados mantidos para correcao; edite a linha para tentar novamente.");
            }
            finally
            {
                Mouse.OverrideCursor = null;
                produtos.IsHitTestVisible = true;
                cbPlanilha.IsEnabled = true;
                _gravandoProduto = false;
            }
        }

        private void OnRowValidating(object sender, GridViewRowValidatingEventArgs e)
        {
            if (e.Row?.Item is not ProdutoModel data) return;
            foreach (var erro in CadastroProdutoViewModel.ValidarProduto(data))
                AddValidation(e, erro.Campo, erro.Mensagem);
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            //((MainWindow)Application.Current.MainWindow)._mdi.Items.Remove(this);
        }

        private void OnAdicionalClick(object sender, RoutedEventArgs e)
        {
            if (DataContext is not CadastroProdutoViewModel vm ||
                sender is not RadButton { DataContext: ProdutoModel produto })
            {
                return;
            }

            vm.Produto = produto;

            if (produto.codigo is null or 0)
            {
                RadWindow.Alert("Grave o produto antes de abrir as descrições adicionais.");
                return;
            }

            if (vm.RowDataCommand?.CanExecute(produto) == true)
                vm.RowDataCommand.Execute(produto);
        }

        private static void AddValidation(GridViewRowValidatingEventArgs e, string propertyName, string message)
        {
            e.IsValid = false;
            e.ValidationResults.Add(new GridViewCellValidationResult
            {
                ErrorMessage = message,
                PropertyName = propertyName
            });
        }

        private static string NormalizarInativo(string? valor)
        {
            return string.Equals(valor?.Trim(), "-1", StringComparison.OrdinalIgnoreCase) ? "-1" : "0";
        }
    }

    public class CadastroProdutoViewModel : INotifyPropertyChanged
    {
        private static NpgsqlConnection CreateConnection()
        {
            return new NpgsqlConnection(DataBaseSettings.Instance.ConnectionString);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public void RaisePropertyChanged(string propName)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }

        private ObservableCollection<RelplanModel> _planilhas;
        public ObservableCollection<RelplanModel> Planilhas
        {
            get { return _planilhas; }
            set { _planilhas = value; RaisePropertyChanged("Planilhas"); }
        }
        private RelplanModel _planilha;
        public RelplanModel Planilha
        {
            get { return _planilha; }
            set { _planilha = value; RaisePropertyChanged("Planilha"); }
        }

        private ProdutoModel _produto;
        public ProdutoModel Produto
        {
            get { return _produto; }
            set { _produto = value; RaisePropertyChanged("Produto"); }
        }

        private ObservableCollection<ProdutoModel> _produtos;
        public ObservableCollection<ProdutoModel> Produtos
        {
            get { return _produtos; }
            set { _produtos = value; RaisePropertyChanged("Produtos"); }
        }

        private ClasseSolicitCompra _classeSolicitCompra;
        public ClasseSolicitCompra ClasseSolicitCompra
        {
            get { return _classeSolicitCompra; }
            set { _classeSolicitCompra = value; RaisePropertyChanged("ClasseSolicitCompra"); }
        }

        private ObservableCollection<ClasseSolicitCompra> _classeSolicitCompras;
        public ObservableCollection<ClasseSolicitCompra> ClasseSolicitCompras
        {
            get { return _classeSolicitCompras; }
            set { _classeSolicitCompras = value; RaisePropertyChanged("ClasseSolicitCompras"); }
        }

        private FamiliaProdModel _familiaProd;
        public FamiliaProdModel FamiliaProd
        {
            get { return _familiaProd; }
            set { _familiaProd = value; RaisePropertyChanged("FamiliaProd"); }
        }

        private ObservableCollection<FamiliaProdModel> _familiaProds;
        public ObservableCollection<FamiliaProdModel> FamiliaProds
        {
            get { return _familiaProds; }
            set { _familiaProds = value; RaisePropertyChanged("FamiliaProds"); }
        }

        private ICommand rowDataCommand { get; set; }
        public ICommand RowDataCommand
        {
            get { return rowDataCommand; }
            set { rowDataCommand = value; }
        }

        public CadastroProdutoViewModel()
        {
            rowDataCommand = new RelayCommand(ChangeCanExecute);
        }

        public void ChangeCanExecute(object obj)
        {
            try
            {
                var produtoSelecionado = obj as ProdutoModel ?? this.Produto;
                if (produtoSelecionado == null)
                    return;

                if (produtoSelecionado.codigo is null or 0)
                {
                    RadWindow.Alert("Grave o produto antes de abrir as descrições adicionais.");
                    return;
                }

                var window = new CadastroAdicional(produtoSelecionado)
                {
                    Title = $"Descrição Adicional do produto -> {produtoSelecionado.descricao}",
                    Owner = App.Current.MainWindow,
                    Height = 450,
                    Width = 700
                };
                if (window.ShowDialog() == true) { }
            }
            catch (Exception ex)
            {
                Producao.ErrorDialog.Show(ex, "Erro");
                Application.Current.Dispatcher.Invoke(() => { Mouse.OverrideCursor = null; });
            }
        }


        public async Task<ObservableCollection<RelplanModel>> GetPlanilhasAsync()
        {
            try
            {
                using var conn = CreateConnection();
                var data = await conn.QueryAsync<RelplanModel>(
                    @"SELECT *
                      FROM producao.relplan
                      WHERE ativo = '1'
                      ORDER BY planilha;");
                return new ObservableCollection<RelplanModel>(data);
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async Task<ObservableCollection<ProdutoModel>> GetProdutosAsync(string? planilha)
        {
            try
            {
                using var conn = CreateConnection();
                var data = await conn.QueryAsync<ProdutoModel>(
                    @"SELECT *
                      FROM producao.produtos
                      WHERE planilha = @planilha
                      ORDER BY descricao;",
                    new { planilha });
                return new ObservableCollection<ProdutoModel>(data);
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async Task<ObservableCollection<FamiliaProdModel>> GetFamiliaProdsAsync()
        {
            try
            {
                using var conn = CreateConnection();
                var data = await conn.QueryAsync<FamiliaProdModel>(
                    @"SELECT *
                      FROM compras.tblfamiliaprod
                      ORDER BY nomefamilia;");
                return new ObservableCollection<FamiliaProdModel>(data);
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async Task<ObservableCollection<ClasseSolicitCompra>> GetClassSolicitComprasAsync()
        {
            try
            {
                using var conn = CreateConnection();
                var data = await conn.QueryAsync<ClasseSolicitCompra>(
                    @"SELECT *
                      FROM producao.tbl_classe_solicit_compra
                      ORDER BY classe_solicit_compra;");
                return new ObservableCollection<ClasseSolicitCompra>(data);
            }
            catch (Exception)
            {
                throw;
            }
        }

        internal static System.Collections.Generic.IEnumerable<(string Campo, string Mensagem)> ValidarProduto(ProdutoModel produto)
        {
            if (string.IsNullOrWhiteSpace(produto.planilha))
                yield return (nameof(produto.planilha), "Selecione a PLANILHA.");
            if (string.IsNullOrWhiteSpace(produto.classe_solict_compra))
                yield return (nameof(produto.classe_solict_compra), "Informe a CLASSE COMPRA.");
            if (string.IsNullOrWhiteSpace(produto.familia))
                yield return (nameof(produto.familia), "Informe a FAMILIA COMPRAS.");
            if (string.IsNullOrWhiteSpace(produto.descricao))
                yield return (nameof(produto.descricao), "Informe a DESCRICAO.");
        }

        public async Task<ProdutoModel> SaveAsync(ProdutoModel produto)
        {
            try
            {
                using var conn = CreateConnection();
                var erros = ValidarProduto(produto).Select(e => e.Mensagem).ToArray();
                if (erros.Length > 0) throw new InvalidOperationException(string.Join("\n", erros));
                if (produto.codigo is not null and not 0)
                {
                    var alterados = await conn.ExecuteAsync(
                        @"UPDATE producao.produtos
                          SET descricao = @descricao,
                              planilha = @planilha,
                              cadastrado_por = @cadastrado_por,
                              datacadastro = @datacadastro,
                              familia = @familia,
                              classe_solict_compra = @classe_solict_compra,
                              alterado_por = @alterado_por,
                              data_altera = @data_altera,
                              inativo = @inativo
                          WHERE codigo = @codigo;",
                        produto);
                    if (alterados != 1)
                        throw new InvalidOperationException("Produto nao encontrado para atualizar. Recarregue o cadastro.");
                }
                else
                {
                    produto.codigo = await conn.ExecuteScalarAsync<long>(
                        @"INSERT INTO producao.produtos
                            (descricao, planilha, cadastrado_por, datacadastro, familia,
                             classe_solict_compra, alterado_por, data_altera, inativo)
                          VALUES
                            (@descricao, @planilha, @cadastrado_por, @datacadastro, @familia,
                             @classe_solict_compra, @alterado_por, @data_altera, @inativo)
                          RETURNING codigo;",
                        produto);
                }

                return produto;
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async Task UpdateInativoAsync(ProdutoModel produto)
        {
            using var conn = CreateConnection();
            var alterados = await conn.ExecuteAsync(
                """
                UPDATE producao.produtos
                SET inativo = @inativo,
                    alterado_por = @alterado_por,
                    data_altera = @data_altera
                WHERE codigo = @codigo;
                """,
                produto);
            if (alterados != 1)
                throw new InvalidOperationException("Produto nao localizado para alterar INATIVO.");
        }

    }
}
