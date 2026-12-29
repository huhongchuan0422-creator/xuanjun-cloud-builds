partial class Workspace {
 sealed class CenterSession {
  public sealed class Metric {public long? previous{get;set;}public string delta{get;set;}public string label{get;set;}public long value{get;set;}}
  public sealed class Series {public string metric{get;set;}public Metric[] points{get;set;}}
  public sealed class Operating {public Series trend{get;set;}public Series composition{get;set;}public string comparison{get;set;}public string[] insights{get;set;}public long expires{get;set;}public long asOf{get;set;}public string period{get;set;}public Metric[] metrics{get;set;}}
 }
}
