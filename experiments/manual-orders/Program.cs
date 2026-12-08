var folder=Path.GetFullPath(args.FirstOrDefault()??"experiments/manual-orders/results");Directory.CreateDirectory(folder);
if(args.Contains("--extension")){CampaignExtensionStudy.Run(folder);return;}
if(args.Contains("--stars")){StarFeasibilityStudy.Run(folder);return;}
if(args.Contains("--stars-replay")){StarCampaignReplay.Run(folder);return;}
SelfTests.RunAll(folder);if(args.Contains("--study")||args.Contains("--quick"))Research.RunStudy(folder,args.Contains("--quick"));
if(args.Contains("--campaign"))Continuous.RunAll(folder);if(args.Contains("--side"))Research.SideStudy(folder);if(args.Contains("--verify"))Research.VerifyEvidence(folder);if(args.Contains("--timing"))FirstWaveTimingStudy.Run(folder);
