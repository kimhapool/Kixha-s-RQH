use anyhow::{Context, Result, bail, ensure};
use sar::{Archive, Password};
use std::{
    io::{self, IsTerminal, Write},
    path::PathBuf,
    time::{Duration, Instant},
};

const HELP: &str = r#"Sunken ARchive 1.0.0   •   SAR 전용 압축 도구

  sar a [-0|-1|-2|-3] [-p] 자료.sar 파일 또는 폴더 ...
  sar l 자료.sar
  sar t 자료.sar
  sar x 자료.sar [새폴더] [내부경로 ...]

  a  새로 압축     l  목록     t  무결성 검사     x  압축 풀기
  -0 저장          -1 빠르게   -2 표준 (기본값)  -3 최대
  -p 암호 설정     --password-stdin  표준 입력에서 암호 한 줄 읽기

기존 경로는 덮어쓰지 않습니다. 내부경로는 목록의 / 구분자를 사용하세요.
예) sar x 자료.sar 복원 "문서/보고서.txt"
"#;
fn run() -> Result<()> {
    let mut it = std::env::args().skip(1);
    let cmd = it.next().unwrap_or_default();
    if matches!(cmd.as_str(), "" | "help" | "-h" | "--help" | "/?") {
        print!("{HELP}");
        return Ok(());
    }
    if matches!(cmd.as_str(), "--version" | "-V") {
        println!("Sunken ARchive 1.0.0");
        return Ok(());
    }
    ensure!(matches!(cmd.as_str(), "a" | "l" | "x" | "t"), "{HELP}");
    let mut paths = vec![];
    let mut level = 2;
    let mut ask = false;
    let mut piped = false;
    let mut opts = true;
    for a in it {
        if opts && a.starts_with('-') {
            match a.as_str() {
                "--" => opts = false,
                "-p" => ask = true,
                "--password-stdin" => piped = true,
                "-0" | "-1" | "-2" | "-3" if cmd == "a" => level = a.as_bytes()[1] - b'0',
                _ => bail!("알 수 없는 옵션 {a}"),
            }
        } else {
            paths.push(a)
        }
    }
    let path = PathBuf::from(paths.first().context(HELP)?);
    if cmd == "a" {
        ensure!(paths.len() > 1, HELP)
    } else if cmd != "x" {
        ensure!(paths.len() == 1, HELP)
    }
    let mut pw = Password::default();
    let required = cmd != "a" && sar::locked(&path)?;
    if piped {
        io::stdin().read_line(&mut pw)?;
        while pw.ends_with(['\n', '\r']) {
            pw.pop();
        }
        ensure!(!pw.is_empty(), "빈 암호는 사용할 수 없습니다");
    } else if ask || required {
        ensure!(
            io::stdin().is_terminal(),
            "--password-stdin 옵션이 필요합니다"
        );
        pw = Password::new(rpassword::prompt_password("암호 입력  ")?);
        ensure!(!pw.is_empty(), "빈 암호는 사용할 수 없습니다");
        if cmd == "a" {
            ensure!(
                pw == Password::new(rpassword::prompt_password("암호 확인  ")?),
                "암호가 일치하지 않습니다"
            )
        }
    }
    let mut last = Instant::now();
    let terminal = io::stderr().is_terminal();
    let mut progress = |_: &str, done: u64, total: u64| -> Result<()> {
        if terminal && total > 0 && last.elapsed() > Duration::from_millis(180) {
            eprint!(
                "\r{:5.1}%  {} / {} B  \r",
                100. * done as f64 / total as f64,
                done,
                total
            );
            let _ = io::stderr().flush();
            last = Instant::now()
        }
        Ok(())
    };
    if cmd == "a" {
        sar::create(
            &path,
            &paths[1..].iter().map(PathBuf::from).collect::<Vec<_>>(),
            level,
            &pw,
            &mut progress,
        )?;
        println!(
            "압축 완료  {}  ({} B)",
            path.display(),
            path.metadata()?.len()
        );
    } else {
        let mut arc = Archive::open(&path, &pw)?;
        match cmd.as_str() {
            "l" => {
                println!("유형\t원본(B)\t저장(B)\t경로");
                for e in &arc.catalog.entries {
                    println!(
                        "{}\t{}\t{}\t{}",
                        if e.dir { "DIR" } else { "FILE" },
                        e.size,
                        e.stored,
                        e.name
                    )
                }
                println!("{}개 항목  {} B", arc.catalog.entries.len(), arc.total);
            }
            "t" => {
                arc.run(None, &[], &mut progress)?;
                println!("검사 완료  {}개 항목 정상", arc.catalog.entries.len())
            }
            _ => {
                let dest = paths
                    .get(1)
                    .map(PathBuf::from)
                    .unwrap_or_else(|| sar::unique(path.with_extension("")));
                arc.run(Some(&dest), paths.get(2..).unwrap_or(&[]), &mut progress)?;
                println!("압축 풀기 완료  {}", dest.display());
            }
        }
    }
    Ok(())
}
fn main() -> std::process::ExitCode {
    match run() {
        Ok(()) => std::process::ExitCode::SUCCESS,
        Err(e) => {
            eprintln!("SAR 오류  {e:#}");
            std::process::ExitCode::FAILURE
        }
    }
}
