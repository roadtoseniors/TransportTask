using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace TransportTask
{
    [Serializable]
    public class ConstraintData
    {
        [XmlArrayItem("Coefficient")]
        public List<double> Coefficients { get; set; } = new List<double>();
        public string Sign { get; set; } = "<=";
        public double RightSide { get; set; }
    }

    [Serializable]
    [XmlRoot("LinearProgrammingTask")]
    public class TaskData
    {
        [XmlArrayItem("Coefficient")]
        public List<double> Objective { get; set; } = new List<double>();
        [XmlArrayItem("Constraint")]
        public List<ConstraintData> Constraints { get; set; } = new List<ConstraintData>();
        public bool IsMaximization { get; set; } = true;
    }
}
