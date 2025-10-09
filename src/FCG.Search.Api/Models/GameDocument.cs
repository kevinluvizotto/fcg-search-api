namespace FCG.Search.Api.Models
{
    public class GameDocument
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Genre { get; set; } = "";
        public decimal Price { get; set; }
        public int Popularity { get; set; } // baseado em número de compras
    }
}