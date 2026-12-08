using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace TransportTask
{
    public enum ConstraintSign
    {
        LessOrEqual,
        GreaterOrEqual,
        Equal
    }

    [Serializable]
    public class LinearConstraint
    {
        public double[] Coefficients { get; set; }
        public ConstraintSign Sign { get; set; }
        public double RightPart { get; set; }

        public LinearConstraint()
        {
            Coefficients = new double[0];
        }
    }

    [Serializable]
    [XmlRoot("LinearProgrammingTask")]
    public class LinearProgrammingTask
    {
        public bool IsMaximization { get; set; }
        public double[] Objective { get; set; }
        [XmlArrayItem("Constraint")]
        public LinearConstraint[] Constraints { get; set; }

        public LinearProgrammingTask()
        {
            IsMaximization = true;
            Objective = new double[0];
            Constraints = new LinearConstraint[0];
        }
    }
}
