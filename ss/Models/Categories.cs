using System;
using System.Collections.Generic;

namespace ss.Models;

public partial class Categories
{
    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = null!;

    public virtual ICollection<Document> Documents { get; set; } = new List<Document>();
}
