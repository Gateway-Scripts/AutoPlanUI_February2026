using AutoPlanUI.Helpers;
using AutoPlanUI.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Design;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using VMS.TPS.Common.Model.API;
using VMS.TPS.Common.Model.Types;

namespace AutoPlanUI
{
    public class MainViewModel : ViewModelBase
    {
        
        public ObservableCollection<RapidPlanModel> RapidPlanModels { get; set; }
        public RapidPlanModel SelectedRapidPlanModel { get; set; }
        private double _progressValue;

        public double ProgressValue
        {
            get { return _progressValue; }
            set { SetProperty(ref _progressValue, value); }
        }

        private EsapiWorker _esapiWorker;


        //property for button command binding.
        public RelayCommand CreatePlanCommand { get; private set; }
        public MainViewModel(EsapiWorker esapiWorker)
        {
            _esapiWorker = esapiWorker;
            CreatePlanCommand = new RelayCommand(CreatePlan);
            
            RapidPlanModels = new ObservableCollection<RapidPlanModel>();
            BindingOperations.EnableCollectionSynchronization(RapidPlanModels, new object());
            FillRapidPlanModels();
            
        }

        private void FillRapidPlanModels()
        {
            _esapiWorker.Run(_sc =>
            {
                foreach (var rp in _sc.Calculation.GetDvhEstimationModelSummaries())
                {
                    RapidPlanModels.Add(new RapidPlanModel
                    {
                        Name = rp.Name,
                        TreatmentSite = rp.TreatmentSite
                    });
                }
            });
        }

        private void CreatePlan(object obj)
        {
            _esapiWorker.Run(_sc =>
            {

                ProgressValue = 0;
                // TODO: Add your code here.
                Patient patient = _sc.Patient;
                if (patient == null) { Console.WriteLine("Invalid patient Id"); return; }
                Console.WriteLine($"Patient open: {patient.Name}");

                //require code before making any modifications to the patient!
                patient.BeginModifications();
                //LINQ => LAnguage integrated query
                //object collection.LinqExpression(placeholder=>placeholder[.operation]);
                int clinicCourses = patient.Courses.Count(c => c.Id.StartsWith("C"));
                //$ => string interpolation. $"this is text {C# variable}"
                string courseId = $"C{clinicCourses + 1} {DateTime.Now.Year}";
                Course course = null;
                if (patient.Courses.Any(c => c.Id.Equals(courseId, StringComparison.OrdinalIgnoreCase)))
                {
                    course = patient.Courses.First(c => c.Id.Equals(courseId, StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    course = patient.AddCourse();
                    course.Id = courseId;
                }
                ProgressValue += 5;
                //when performing automation use the most specific class type possible.
                //user must have the structureset open to run this script.
                StructureSet structureSet = _sc.StructureSet;
                ExternalPlanSetup plan = course.AddExternalPlanSetup(structureSet);
                Console.WriteLine($"Plan {plan.Id} created on course {course.Id}");
                ProgressValue += 5;
                plan.SetPrescription(28, new DoseValue(250, DoseValue.DoseUnit.cGy), 1.0);
                Structure target = structureSet.Structures.First(st => st.DicomType == "PTV");
                StringBuilder targetErr = new StringBuilder();
                plan.SetTargetStructureIfNoDose(target, targetErr);
                Console.WriteLine($"Rx set to {plan.TotalDose} in {plan.NumberOfFractions}fx on {target.Id}");
                ProgressValue += 5;

                ExternalBeamMachineParameters parameters = new ExternalBeamMachineParameters("GS_TrueBeam",
                    "10X",//X must be capital
                       600,
                       "ARC",
                       null);

                for (int i = 0; i < 2; i++)
                {
                    Beam beam = plan.AddConformalArcBeam(parameters,
                        0,//collimator
                        20,//# of control points
                        i % 2 == 0 ? 179 : 181,//if i/2 remainder is 0, use 179 else use 181
                        i % 2 == 0 ? 181 : 179,
                        i % 2 == 0 ? GantryDirection.CounterClockwise : GantryDirection.Clockwise,
                        0,
                        target.CenterPoint);//isocenter
                                            //structureSet.Image.UserOrigin;
                                            //VVector math (e.g. structureSet.Image.UserOrigin + new VVector(0,0,50));
                    beam.FitCollimatorToStructure(new FitToStructureMargins(10), target, true, true, false);
                }
                Console.WriteLine($"Added {plan.Beams.Count()} fields");
                ProgressValue += 10;
                //
                var rpModel = _sc.Calculation.GetDvhEstimationModelSummaries().FirstOrDefault(m => m.Name.Equals(SelectedRapidPlanModel.Name));
                //plan structures are the key, RP structures are the value.
                Dictionary<string, string> structureMatches = new Dictionary<string, string>();
                Dictionary<string, DoseValue> targetMatches = new Dictionary<string, DoseValue>();
                var rpStructures = _sc.Calculation.GetDvhEstimationModelStructures(rpModel.ModelUID);
                foreach (var structure in structureSet.Structures)
                {
                    //check first the rapidplan model structure on ID, then check on structure code.
                    if (rpStructures.Any(rps => rps.Id.Equals(structure.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        var rpStructure = rpStructures.First(rps => rps.Id.Equals(structure.Id, StringComparison.OrdinalIgnoreCase));
                        structureMatches.Add(structure.Id, rpStructure.Id);
                        if (rpStructure.StructureType == DVHEstimationStructureType.PTV)
                        {
                            targetMatches.Add(structure.Id, plan.TotalDose);
                        }
                        Console.WriteLine($"Matched on id: {structure.Id} => {rpStructure.Id}");
                    }
                    //check first the rapidplan model structure on ID, then check on structure code.
                    else if (structure.StructureCode != null && rpStructures.Any(rps => rps.StructureCodes.Any(sc => sc.Code == structure.StructureCode.Code)))
                    {
                        var rpStructure = rpStructures.First(rps => rps.StructureCodes.Any(sc => sc.Code == structure.StructureCode.Code));
                        structureMatches.Add(structure.Id, rpStructure.Id);
                        if (rpStructure.StructureType == DVHEstimationStructureType.PTV)
                        {
                            targetMatches.Add(structure.Id, plan.TotalDose);
                        }
                        Console.WriteLine($"Matched on code: {structure.Id} => {rpStructure.Id}");
                    }
                }

                Console.WriteLine("Calculating DVH Estimates...");
                plan.CalculateDVHEstimates(rpModel.Name, targetMatches, structureMatches);
                ProgressValue += 20;
                //Rapidplan through ESAPI does not implement any NTO
                plan.OptimizationSetup.AddAutomaticNormalTissueObjective(100);
                Console.WriteLine("Optimizing...");
                plan.OptimizationSetup.UseJawTracking = true;
                plan.OptimizeVMAT(new OptimizationOptionsVMAT(OptimizationIntermediateDoseOption.UseIntermediateDose,
                    "Millennium 120"));
                ProgressValue += 40;
                Console.WriteLine("Calculating Dose...");
                plan.CalculateDose();
                ProgressValue += 15;
                Console.WriteLine("Saving Modifications...");
            });
        }
    }
}
