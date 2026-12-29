//! 이 컴퓨터 안에서만 쓰는 작은 HTTP/1.1 서버. 연결마다 스레드 하나
use std::io::{BufRead, BufReader, Read, Write};
use std::net::{TcpListener, TcpStream};

pub struct Request {
    pub post: bool,
    pub path: String, // 물음표 앞
    pub query: String,
    pub body: Vec<u8>,
}
impl Request {
    /// 물음표 뒤의 name=값
    pub fn get(&self, name: &str) -> Option<&str> {
        self.query.split('&').find_map(|p| p.split_once('=').filter(|(k, _)| *k == name).map(|p| p.1))
    }
}
pub struct Reply {
    pub code: u16,
    pub json: bool,
    pub body: Vec<u8>,
}

const MOST: usize = 1 << 24; // 받는 글의 크기

pub fn serve(port: u16, answer: fn(Request) -> Reply) -> std::io::Result<impl FnOnce()> {
    let l = TcpListener::bind(("127.0.0.1", port))?; // 이미 실행 중이면 오류
    Ok(move || {
        std::thread::spawn(move || {
            for s in l.incoming().flatten() {
                std::thread::spawn(move || {
                    let _ = talk(s, port, answer); // 답을 기다리던 화면이 요청을 끊거나 창이 닫힌 것은 정상
                });
            }
        });
    })
}

/// 다른 웹사이트가 이 서버를 몰래 호출하지 못하게 막는다
fn ours(v: &str, port: u16) -> bool {
    v == format!("127.0.0.1:{port}") || v == format!("localhost:{port}")
}

fn talk(s: TcpStream, port: u16, answer: fn(Request) -> Reply) -> std::io::Result<()> {
    s.set_nodelay(true)?;
    let (mut r, mut w) = (BufReader::new(s.try_clone()?), s);
    loop {
        let mut line = String::new();
        if r.by_ref().take(1 << 16).read_line(&mut line)? == 0 {
            return Ok(());
        }
        let mut p = line.split_whitespace();
        let (method, target) = (p.next().unwrap_or("").to_string(), p.next().unwrap_or("").to_string());
        let (mut size, mut host, mut origin, mut last) = (0usize, false, true, false);
        loop {
            line.clear();
            if r.by_ref().take(1 << 16).read_line(&mut line)? == 0 {
                return Ok(());
            }
            let Some((k, v)) = line.trim_end().split_once(':') else {
                if line.trim_end().is_empty() { break } else { continue }
            };
            let v = v.trim();
            match k.to_ascii_lowercase().as_str() {
                "content-length" => size = v.parse().unwrap_or(0),
                "host" => host = ours(v, port),
                "origin" => origin = v.split_once("://").is_some_and(|(_, h)| ours(h, port)),
                "connection" => last = v.eq_ignore_ascii_case("close"),
                _ => {}
            }
        }
        let refuse = if !host || !origin { Some(403) } else if size > MOST { Some(413) } else if method != "GET" && method != "POST" { Some(501) } else { None };
        let out = match refuse {
            Some(code) => {
                last = true;
                Reply { code, json: true, body: b"{\"error\":\"refused\"}".to_vec() }
            }
            None => {
                let mut body = vec![0; size];
                r.read_exact(&mut body)?;
                let (path, query) = target.split_once('?').unwrap_or((&target, ""));
                let q = Request { post: method == "POST", path: path.into(), query: query.into(), body };
                std::panic::catch_unwind(|| answer(q)).unwrap_or(Reply { code: 500, json: true, body: b"{\"error\":\"Unexpected error\"}".to_vec() })
            }
        };
        let why = match out.code { 200 => "OK", 204 => "No Content", 400 => "Bad Request", 403 => "Forbidden", 404 => "Not Found", 409 => "Conflict", 413 => "Too Large", _ => "Error" };
        let mut head = format!("HTTP/1.1 {} {why}\r\nContent-Type: {}\r\nCache-Control: no-store\r\n", out.code, if out.json { "application/json; charset=utf-8" } else { "application/octet-stream" });
        if out.code != 204 {
            head += &format!("Content-Length: {}\r\n", out.body.len());
        }
        head += if last { "Connection: close\r\n\r\n" } else { "\r\n" };
        let mut all = head.into_bytes();
        all.extend(&out.body);
        w.write_all(&all)?;
        if last {
            return Ok(());
        }
    }
}
