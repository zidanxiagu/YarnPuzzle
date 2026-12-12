"""Stage the completion acceptance probe in a separate Unity project copy."""
from pathlib import Path
import argparse
import shutil

def stage(target):
    project=Path(__file__).resolve().parents[2]
    target=Path(target).resolve()
    if target==project or project in target.parents or not (target/'ProjectSettings/ProjectVersion.txt').is_file():
        raise ValueError("Expected an independent Unity project copy outside the source project")
    scripts=target/'Assets/Scripts/Presentation'
    capture=scripts/'ApprovedWarmCapture.cs'
    text=capture.read_text()
    anchor='app = FindObjectOfType<YarnScapesApp>();'
    addition='''\n            if (Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "--settlement-review")>=0)
            {
                yield return RunSettlementReview();
                yield break;
            }'''
    output_anchor='int index = Array.IndexOf(args, "--approved-warm-output");'
    mobile_path='''\n            if (Application.isMobilePlatform) return Path.Combine(Application.persistentDataPath,"SettlementProof");'''
    if addition not in text:
        if anchor not in text or output_anchor not in text:raise ValueError("Unexpected Bootstrap capture launcher")
        text=text.replace(anchor,anchor+addition,1).replace(output_anchor,output_anchor+mobile_path,1)
        capture.write_text(text)
    shutil.copyfile(Path(__file__).with_name('SettlementProbe.cs.txt'),scripts/'ApprovedWarmSettlementProbe.cs')
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('isolated_project');stage(parser.parse_args().isolated_project)
