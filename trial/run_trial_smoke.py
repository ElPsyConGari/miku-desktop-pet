"""Run the normal Windows player with isolated profiles and an explicit in-game test flag."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE=Path(__file__).resolve().parent
DELIVERY=HERE.parents[2]/"初音桌宠交付"


def run(player,pack,out,full):
    launcher=player/"启动初音桌宠.exe"
    check=out/"package-check.json"
    subprocess.run([launcher,"--check-package",check],check=True)
    assert json.loads(check.read_text(encoding="utf-8-sig"))["ready"]
    for edition in ("public","personal"):
        if edition=="personal" and not pack:
            continue
        profile=out/edition
        subprocess.run([launcher,"--prepare-profile",profile],check=True)
        settings=profile/"settings.json"
        config=json.loads(settings.read_text(encoding="utf-8-sig"))
        assert Path(config["selectedModelPath"]).resolve()==(player/"avatar/YYB-Miku-Desktop.vrm").resolve()
        config["petVolume"]=0
        settings.write_text(json.dumps(config,ensure_ascii=False),encoding="utf8")
        if edition=="personal":
            subprocess.run([player/"导入曲包.exe","--import",pack,profile],check=True)
        log=profile/"player.log"
        args=[player/"MateEngine/MateEngineX.exe","--datadir",profile,"-logFile",log,
              "--yyb-gaze-test","--yyb-trial-player-test","-screen-fullscreen","0"]
        if full: args.append("--yyb-trial-full-play")
        print(f"Starting {edition}: {log}",flush=True)
        subprocess.run(args,cwd=player/"MateEngine",check=True,timeout=1800 if full else 290)
        report=log.read_text(encoding="utf-8-sig",errors="replace")
        assert "[trial PASS]" in report, log
        assert "chat ready without native model" in report and "native chat bubble:" in report,log
        assert "at AvatarHideHandler.SetHide" not in report, "avatar hide component fired before Animator initialization"
        ids=[] if edition=="public" and not (player/"profile/builtin-five").is_file() else ["mikumiku","mothergoose","senbonzakura","spider","romeo"]
        for code in ids:
            assert "[YYB dance state] "+code+" VMD" in report,code
        print(f"PASS {edition}: {len(ids)} complete song motions, menu rows and both games",flush=True)


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player",type=Path,default=DELIVERY/"初音未来桌宠试玩版")
    parser.add_argument("--pack",type=Path)
    parser.add_argument("--full",action="store_true",help="Play every installed song through to its last beat.")
    parser.add_argument("--copy",action="store_true",help="Run a fresh relocated copy of the entire player.")
    parser.add_argument("--out",type=Path,help="Output folder for separate profiles and player logs.")
    args=parser.parse_args()
    base=HERE/"build/smoke"
    base.mkdir(parents=True,exist_ok=True)
    out=args.out or Path(tempfile.mkdtemp(prefix="首次 游玩-",dir=base))
    out=out.resolve()
    out.mkdir(parents=True,exist_ok=True)
    player=args.player.resolve()
    if args.copy:
        dest=out/"初音 便携版"
        print(f"Copying complete player to {dest}",flush=True)
        shutil.copytree(player,dest)
        player=dest
    pack=args.pack.resolve() if args.pack else None
    run(player,pack,out,args.full)
