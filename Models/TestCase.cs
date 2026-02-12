using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AITestWorker.Models
{
    public class TestCase
    {
        public string Endpoint { get; set; }
        public string Method { get; set; }
        public object Payload { get; set; }
        public string ContentType { get; set; } // "json" or "form"
        public Dictionary<string, object> RouteParams { get; set; }
        public Dictionary<string, object> QueryParams { get; set; }
        public Dictionary<string, object> Body { get; set; }
        public int ExpectedStatus { get; set; }
        
    }
}
