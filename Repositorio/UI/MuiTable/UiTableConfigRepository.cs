using MiApp.DTOs.DTOs.UI.MuiTable;
using MiApp.Models.Models.UI.MuiTable;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.UI.MuiTable
{
    public interface IUiTableConfigRepository
    {
        Task<List<UiColumnDto>> GetColumnsAsync(string defaultDbAlias, string tableId);
    }

    public sealed class UiTableConfigRepository : IUiTableConfigRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public UiTableConfigRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<List<UiColumnDto>> GetColumnsAsync(string defaultDbAlias, string tableId)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias) || string.IsNullOrWhiteSpace(tableId))
            {
                return [];
            }

            var options = new QueryOptions
            {
                TableName = "ui_table_columns",
                Columns =
                [
                    "id",
                    "table_id",
                    "column_name",
                    "ui_key",
                    "header_alias",
                    "data_type",
                    "render_type",
                    "visible",
                    "sortable",
                    "display_order",
                    "width",
                    "align",
                    "is_action_column"
                ],
                Filters = new Dictionary<string, object>
                {
                    { "table_id", tableId }
                },
                OrderByFields =
                [
                    new OrderByField { Column = "display_order", Direction = "ASC" }
                ],
                DefaultAlias = defaultDbAlias
            };

            var query = await _dapperCrudEngine.GetAllAsync<ui_table_columns>(options);
            if (!query.Success || query.Data == null)
            {
                return [];
            }

            return query.Data.Select(c => new UiColumnDto
            {
                Key = string.IsNullOrWhiteSpace(c.ui_key) ? c.column_name : c.ui_key,
                ColumnName = c.column_name,
                HeaderName = string.IsNullOrWhiteSpace(c.header_alias) ? c.column_name : c.header_alias,
                DataType = string.IsNullOrWhiteSpace(c.data_type) ? "text" : c.data_type,
                RenderType = string.IsNullOrWhiteSpace(c.render_type) ? "grid_text" : c.render_type,
                Visible = c.visible == 1,
                Sortable = c.sortable == 1,
                Order = c.display_order,
                Width = c.width <= 0 ? 120 : c.width,
                Align = string.IsNullOrWhiteSpace(c.align) ? "left" : c.align,
                IsActionColumn = c.is_action_column == 1
            }).ToList();
        }
    }
}
