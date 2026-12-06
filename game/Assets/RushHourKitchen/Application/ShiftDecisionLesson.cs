using System;
using RHK.Application.Contracts;
namespace RHK.Application
{
 // Experiment uses an always-visible, non-blocking instruction next to real queue controls.
 public sealed class ShiftDecisionLesson
 {
  public bool NeedsPause=>false;
  public DecisionLessonView View=>null;
  public void Skip(){}
  public bool Continue()=>false;
  public void Observe(GameSnapshot game,Func<long,DecisionForecast> preview=null){}
 }
}
