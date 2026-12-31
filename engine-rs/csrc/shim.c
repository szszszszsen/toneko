// FFmpeg과 .NET을 Rust에서 부르기 쉽게 감싼 것.
// FFmpeg의 구조체 모양은 헤더(include)에서 오고, 함수는 처음 쓸 때 av 폴더의 dll에서 찾는다. dll의 이름에는 해시가 붙어 있어 앞부분으로 찾는다.
#ifdef _WIN32
#include <windows.h>
#else
#define _snprintf snprintf
#endif
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
#include <libavutil/avutil.h>
#include <libavutil/channel_layout.h>
#include <libavutil/dict.h>
#include <libavutil/frame.h>
#include <libavutil/imgutils.h>
#include <libavutil/log.h>
#include <libavutil/opt.h>
#include <libavcodec/avcodec.h>
#include <libavformat/avformat.h>
#include <libswresample/swresample.h>
#include <libswscale/swscale.h>
#include <soxr.h>

// ---------- dll ----------
enum { UTIL, CODEC, FORMAT, SWR, SWS, LIBS };
#ifdef _WIN32
static const wchar_t *NAMES[LIBS] = { L"avutil-60*.dll", L"avcodec-62*.dll", L"avformat-62*.dll", L"swresample-6*.dll", L"swscale-9*.dll" };
#endif
#define ALL(X) \
    X(UTIL, av_strerror) X(UTIL, av_log_set_level) X(UTIL, av_dict_get) X(UTIL, av_dict_set) X(UTIL, av_dict_free) X(UTIL, av_frame_alloc) X(UTIL, av_frame_free) \
    X(UTIL, av_frame_get_buffer) X(UTIL, av_get_sample_fmt_name) X(UTIL, av_get_bytes_per_sample) X(UTIL, av_channel_layout_compare) \
    X(UTIL, av_channel_layout_default) X(UTIL, av_channel_layout_copy) X(UTIL, av_channel_layout_uninit) \
    X(CODEC, avcodec_find_decoder) X(CODEC, avcodec_find_encoder) X(CODEC, avcodec_alloc_context3) X(CODEC, avcodec_free_context) \
    X(CODEC, avcodec_parameters_to_context) X(CODEC, avcodec_open2) X(CODEC, avcodec_send_packet) X(CODEC, avcodec_receive_frame) \
    X(CODEC, avcodec_send_frame) X(CODEC, avcodec_receive_packet) X(CODEC, avcodec_flush_buffers) X(CODEC, avcodec_profile_name) \
    X(CODEC, av_packet_alloc) X(CODEC, av_packet_free) X(CODEC, av_packet_unref) \
    X(FORMAT, avformat_alloc_context) X(FORMAT, avformat_open_input) X(FORMAT, avformat_close_input) X(FORMAT, avformat_find_stream_info) \
    X(FORMAT, av_read_frame) X(FORMAT, av_seek_frame) \
    X(SWR, swr_alloc_set_opts2) X(SWR, swr_init) X(SWR, swr_free) X(SWR, swr_convert) X(SWR, swr_get_out_samples) \
    X(SWS, sws_alloc_context) X(SWS, sws_free_context) X(SWS, sws_scale_frame)
#ifdef _WIN32
#define DECL(lib, f) static __typeof__(&f) p_##f;
ALL(DECL)

static INIT_ONCE once = INIT_ONCE_STATIC_INIT;
static wchar_t folder[MAX_PATH * 2];
static int loaded;

static BOOL CALLBACK load(PINIT_ONCE o, PVOID a, PVOID *b) {
    HMODULE h[LIBS];
    for (int i = 0; i < LIBS; i++) {
        wchar_t p[MAX_PATH * 3]; WIN32_FIND_DATAW d;
        _snwprintf(p, MAX_PATH * 3, L"%s\\%s", folder, NAMES[i]); p[MAX_PATH * 3 - 1] = 0;
        HANDLE f = FindFirstFileW(p, &d); if (f == INVALID_HANDLE_VALUE) return TRUE;
        FindClose(f);
        _snwprintf(p, MAX_PATH * 3, L"%s\\%s", folder, d.cFileName); p[MAX_PATH * 3 - 1] = 0;
        h[i] = LoadLibraryExW(p, NULL, LOAD_WITH_ALTERED_SEARCH_PATH); if (!h[i]) return TRUE;
    }
#define FIND(lib, f) p_##f = (__typeof__(&f))GetProcAddress(h[lib], #f); if (!p_##f) return TRUE;
    ALL(FIND)
    p_av_log_set_level(AV_LOG_QUIET);
    loaded = 1;
    return TRUE;
}
void tk_folder(const wchar_t *w) { wcsncpy(folder, w, MAX_PATH * 2 - 1); }
int tk_load(void) { InitOnceExecuteOnce(&once, load, NULL, NULL); return loaded; }
#else   // 맥에서는 FFmpeg이 엔진 안에 들어 있다
#define DECL(lib, f) static __typeof__(&f) p_##f = f;
ALL(DECL)
static const int loaded = 1;
int tk_load(void) { p_av_log_set_level(AV_LOG_QUIET); return 1; }
#endif
void tk_why(int e, char *to, int cap) { if (!loaded || p_av_strerror(e, to, cap) < 0) _snprintf(to, cap, "Error %d", e); to[cap - 1] = 0; }
int tk_invalid(int e) { return e == AVERROR_INVALIDDATA; }

// ---------- 음원 열기와 풀기 ----------
typedef struct { AVFormatContext *f; AVCodecContext *a, *v; int ai, vi, open_a, over; AVPacket *pkt; AVFrame **q; int qn, qi, qcap; } In;

static AVCodecContext *context(AVStream *s, int threads, int *err) {
    const AVCodec *c = p_avcodec_find_decoder(s->codecpar->codec_id); if (!c) return NULL;
    AVCodecContext *x = p_avcodec_alloc_context3(c); if (!x) { *err = AVERROR(ENOMEM); return NULL; }
    int r = p_avcodec_parameters_to_context(x, s->codecpar); if (r < 0) { p_avcodec_free_context(&x); *err = r; return NULL; }
    x->pkt_timebase = s->time_base; x->thread_count = threads; x->thread_type = threads > 1 ? FF_THREAD_FRAME : FF_THREAD_SLICE;
    return x;
}
void tk_close(In *t) {
    if (!t) return;
    for (int i = t->qi; i < t->qn; i++) p_av_frame_free(&t->q[i]);
    free(t->q); if (t->pkt) p_av_packet_free(&t->pkt);
    if (t->a) p_avcodec_free_context(&t->a); if (t->v) p_avcodec_free_context(&t->v); if (t->f) p_avformat_close_input(&t->f);
    free(t);
}
// threads: 소리를 푸는 스레드 수. 그림은 0(알아서)
In *tk_open(const char *path, int threads, int *err) {
    *err = 0;
    In *t = calloc(1, sizeof(In)); t->ai = t->vi = -1; t->f = p_avformat_alloc_context(); t->f->flags |= AVFMT_FLAG_GENPTS;
    int r = p_avformat_open_input(&t->f, path, NULL, NULL);
    if (r >= 0) r = p_avformat_find_stream_info(t->f, NULL);
    if (r < 0) { *err = r; tk_close(t); return NULL; }
    for (unsigned i = 0; i < t->f->nb_streams; i++) {
        int k = t->f->streams[i]->codecpar->codec_type;
        if (k == AVMEDIA_TYPE_AUDIO && t->ai < 0) { t->ai = i; t->a = context(t->f->streams[i], threads, err); }
        if (k == AVMEDIA_TYPE_VIDEO && t->vi < 0) { t->vi = i; t->v = context(t->f->streams[i], 0, err); }
    }
    if (*err) { tk_close(t); return NULL; }
    t->pkt = p_av_packet_alloc();
    return t;
}
int tk_has(In *t) { return (t->ai >= 0 ? 1 : 0) | (t->vi >= 0 ? 2 : 0); }

// 다음 프레임. NULL이고 *err가 0이면 끝. 깨진 조각만 건너뛴다. *err가 0이 아니면 더 읽을 수 없는 문제
AVFrame *tk_next(In *t, int video, int *err) {
    int want = video ? t->vi : t->ai; AVCodecContext *c = video ? t->v : t->a; *err = 0;
    if (!c) { *err = AVERROR_DECODER_NOT_FOUND; return NULL; }
    if (!t->open_a) { int r = p_avcodec_open2(c, c->codec, NULL); if (r < 0) { *err = r; return NULL; } t->open_a = 1; }
    while (t->qi >= t->qn) {
        t->qi = t->qn = 0;
        if (t->over) return NULL;
        p_av_packet_unref(t->pkt);
        int r = p_av_read_frame(t->f, t->pkt);
        if (r == AVERROR_EOF) { t->over = 1; p_av_packet_unref(t->pkt); t->pkt->time_base = t->f->streams[want]->time_base; }  // 남은 것 비우기
        else if (r == AVERROR_INVALIDDATA) { t->over = 1; return NULL; }
        else if (r < 0) { *err = r; return NULL; }
        else if (t->pkt->stream_index != want) continue;
        r = p_avcodec_send_packet(c, t->pkt);
        if (r == AVERROR_INVALIDDATA) continue;
        if (r < 0) { *err = r; return NULL; }
        for (;;) {
            AVFrame *f = p_av_frame_alloc(); r = p_avcodec_receive_frame(c, f);
            if (r < 0) { p_av_frame_free(&f); if (r == AVERROR(EAGAIN) || r == AVERROR_EOF || r == AVERROR_INVALIDDATA) break; *err = r; return NULL; }
            if (t->qn == t->qcap) t->q = realloc(t->q, (t->qcap = t->qcap * 2 + 8) * sizeof(AVFrame *));
            t->q[t->qn++] = f;
        }
    }
    return t->q[t->qi++];
}
void tk_drop(AVFrame *f) { p_av_frame_free(&f); }
// 프레임의 (시각이 있는지, 시각, 표본 수, 샘플레이트, 채널 수)
int tk_info(AVFrame *f, int64_t *pts, int *n, int *rate, int *ch) { *pts = f->pts; *n = f->nb_samples; *rate = f->sample_rate; *ch = f->ch_layout.nb_channels; return f->pts != AV_NOPTS_VALUE; }
void tk_base(In *t, int *num, int *den, int64_t *start) { AVStream *s = t->f->streams[t->ai]; *num = s->time_base.num; *den = s->time_base.den; *start = s->start_time == AV_NOPTS_VALUE ? 0 : s->start_time; }
int tk_seek(In *t, int64_t ts) {
    int r = p_av_seek_frame(t->f, t->ai, ts, AVSEEK_FLAG_BACKWARD); if (r < 0) return r;
    if (t->open_a) p_avcodec_flush_buffers(t->a);
    for (int i = t->qi; i < t->qn; i++) p_av_frame_free(&t->q[i]);
    t->qi = t->qn = t->over = 0;
    return 0;
}

// ---------- 샘플레이트, 채널, 형식 바꾸기 (항상 채널마다 나눈 float32로) ----------
typedef struct { int mode, rate, set, same; AVChannelLayout in, out; int fmt, inrate; SwrContext *s; float *buf[8]; int cap; } Rs;
// mode 0: 채널 그대로, 1: 모노, 2: 스테레오. rate 0: 그대로
Rs *tk_rs(int mode, int rate) { Rs *r = calloc(1, sizeof(Rs)); r->mode = mode; r->rate = rate; return r; }
void tk_rs_free(Rs *r) { if (!r) return; if (r->s) p_swr_free(&r->s); p_av_channel_layout_uninit(&r->in); p_av_channel_layout_uninit(&r->out); for (int i = 0; i < 8; i++) free(r->buf[i]); free(r); }
static void room(Rs *r, int ch, int n) { if (n <= r->cap) return; for (int i = 0; i < ch; i++) r->buf[i] = realloc(r->buf[i], (size_t)n * 4); r->cap = n; }
// f가 NULL이면 남은 것을 비운다. 표본 수를 돌려준다. 음수면 오류 (-1: 도중에 형식이 바뀌었다). out[0..*ch]에 채널들
int tk_rs_push(Rs *r, AVFrame *f, float **out, int *ch) {
    *ch = 0;
    if (!r->set) {
        if (!f) return 0;
        p_av_channel_layout_copy(&r->in, &f->ch_layout); r->fmt = f->format; r->inrate = f->sample_rate; if (!r->rate) r->rate = f->sample_rate;
        if (r->mode) p_av_channel_layout_default(&r->out, r->mode); else p_av_channel_layout_copy(&r->out, &f->ch_layout);
        r->set = 1; r->same = f->format == AV_SAMPLE_FMT_FLTP && r->rate == f->sample_rate && !p_av_channel_layout_compare(&r->in, &r->out);
        if (!r->same) {
            if (r->out.nb_channels > 8) return -1;
            int e = p_swr_alloc_set_opts2(&r->s, &r->out, AV_SAMPLE_FMT_FLTP, r->rate, &r->in, r->fmt, r->inrate, 0, NULL); if (e < 0) return e;
            e = p_swr_init(r->s); if (e < 0) return e;
        }
    }
    if (r->same) {
        if (!f) return 0;
        if (f->format != AV_SAMPLE_FMT_FLTP) return -1;
        *ch = f->ch_layout.nb_channels; for (int i = 0; i < *ch && i < 8; i++) out[i] = (float *)f->extended_data[i];
        return f->nb_samples;
    }
    if (f && (f->format != r->fmt || f->sample_rate != r->inrate || p_av_channel_layout_compare(&f->ch_layout, &r->in))) return -1;
    int c = *ch = r->out.nb_channels, got = 0;
    if (f) {
        int n = p_swr_get_out_samples(r->s, f->nb_samples); if (n < 0) return n;
        room(r, c, n + 32); got = p_swr_convert(r->s, (uint8_t **)r->buf, n + 32, (const uint8_t **)f->extended_data, f->nb_samples); if (got < 0) return got;
    } else for (;;) {
        room(r, c, got + 4096); uint8_t *to[8]; for (int i = 0; i < c; i++) to[i] = (uint8_t *)(r->buf[i] + got);
        int n = p_swr_convert(r->s, to, 4096, NULL, 0); if (n < 0) return n; if (n == 0) break; got += n;
    }
    for (int i = 0; i < c; i++) out[i] = r->buf[i];
    return got;
}

// ---------- soxr ----------
// split: 채널마다 나눈 소리, vhq: 가장 좋은 품질
soxr_t tk_soxr(double in, double out, unsigned ch, int vhq) {
    soxr_io_spec_t io = soxr_io_spec(SOXR_FLOAT32_I, SOXR_FLOAT32_I); soxr_quality_spec_t q = soxr_quality_spec(vhq ? SOXR_VHQ : SOXR_HQ, 0); soxr_error_t e = NULL;
    soxr_t s = soxr_create(in, out, ch, &e, &io, &q, NULL);
    return e ? NULL : s;
}
// 좌우가 번갈아 있는(또는 한 채널) 소리를 넣고 나온 만큼 받는다. 오류면 음수
int64_t tk_soxr_push(soxr_t s, const float *in, size_t n, float *out, size_t cap) { size_t done = 0; return soxr_process(s, in, n, NULL, out, cap, &done) ? -1 : (int64_t)done; }
double tk_soxr_delay(soxr_t s) { return soxr_delay(s); }
void tk_soxr_free(soxr_t s) { soxr_delete(s); }

// ---------- 파일 정보 ----------
typedef struct { int64_t duration, rate, crate; int hz, ch, bits, video; const char *codec, *fmt, *profile; } Info;
int tk_probe(In *t, Info *i) {
    AVCodecContext *c = t->a; if (!c || c->sample_fmt < 0) return 0;
    i->duration = t->f->duration == AV_NOPTS_VALUE ? 0 : t->f->duration; i->rate = t->f->bit_rate; i->crate = c->bit_rate; i->hz = c->sample_rate; i->ch = c->ch_layout.nb_channels;
    i->bits = p_av_get_bytes_per_sample(c->sample_fmt) * 8; i->video = t->vi >= 0; i->codec = c->codec->name; i->fmt = p_av_get_sample_fmt_name(c->sample_fmt); i->profile = p_avcodec_profile_name(c->codec_id, c->profile);
    return 1;
}
// 태그를 차례로. which 0: 음원 흐름의 것, 1: 파일의 것
void *tk_tag(In *t, int which, void *prev, const char **k, const char **v) {
    const AVDictionaryEntry *e = p_av_dict_get(which ? t->f->metadata : t->f->streams[t->ai]->metadata, "", prev, AV_DICT_IGNORE_SUFFIX);
    if (e) { *k = e->key; *v = e->value; }
    return (void *)e;
}

// ---------- 커버 ----------
static AVFrame *scaled(AVFrame *f, int w, int h, int fmt, int flags, int space) {
    AVFrame *o = p_av_frame_alloc(); o->format = fmt; o->width = w; o->height = h; o->colorspace = f->colorspace; o->color_range = f->color_range; if (space >= 0) o->colorspace = space;
    f->color_trc = o->color_trc = AVCOL_TRC_UNSPECIFIED; f->color_primaries = o->color_primaries = AVCOL_PRI_UNSPECIFIED;
    SwsContext *s = p_sws_alloc_context(); s->threads = 0; s->flags = flags;
    int r = p_av_frame_get_buffer(o, 0); if (r >= 0) r = p_sws_scale_frame(s, o, f);
    p_sws_free_context(&s); if (r < 0) p_av_frame_free(&o);
    return o;
}
// 영상 흐름의 첫 장면을 rgb24로. 없거나 깨졌으면 NULL
static AVFrame *picture(const char *path) {
    int e; In *t = tk_open(path, 1, &e); if (!t) return NULL;
    AVFrame *f = t->vi >= 0 && t->v ? tk_next(t, 1, &e) : NULL, *o = f ? scaled(f, f->width, f->height, AV_PIX_FMT_RGB24, SWS_BILINEAR, -1) : NULL;
    if (f) p_av_frame_free(&f); tk_close(t);
    return o;
}
// path의 그림(없으면 art)을 가운데 정사각형 jpg로. 길이를 돌려주고 *data에 담는다(tk_free로 놓는다). 그림이 없으면 0, 문제가 생기면 음수
int tk_cover(const char *path, const char *art, int most, uint8_t **data) {
    AVFrame *p = path ? picture(path) : NULL; if (!p && art) p = picture(art);
    *data = NULL; if (!p) return 0;
    int n = p->width < p->height ? p->width : p->height, y = (p->height - n) / 2, x = (p->width - n) / 2, size = (n < most ? n : most) / 2 * 2, r = -1, len = 0;
    AVFrame *q = p_av_frame_alloc(); q->format = AV_PIX_FMT_RGB24; q->width = q->height = n; p_av_frame_get_buffer(q, 0);
    for (int i = 0; i < n; i++) memcpy(q->data[0] + (ptrdiff_t)i * q->linesize[0], p->data[0] + (ptrdiff_t)(y + i) * p->linesize[0] + 3 * x, 3 * (size_t)n);
    AVFrame *s = size > 0 ? scaled(q, size, size, AV_PIX_FMT_YUVJ444P, SWS_AREA, AVCOL_SPC_SMPTE170M) : NULL;
    AVCodecContext *c = NULL; AVPacket *k = p_av_packet_alloc(); AVDictionary *d = NULL;
    if (s) {
        const AVCodec *m = p_avcodec_find_encoder(AV_CODEC_ID_MJPEG); c = p_avcodec_alloc_context3(m); c->width = c->height = size; c->pix_fmt = AV_PIX_FMT_YUVJ444P; c->time_base = av_make_q(1, 25); c->thread_count = 0; c->thread_type = FF_THREAD_SLICE;
        p_av_dict_set(&d, "qmin", "3", 0); p_av_dict_set(&d, "qmax", "3", 0); s->pts = 0; s->pict_type = AV_PICTURE_TYPE_NONE;
        r = p_avcodec_open2(c, m, &d); if (r >= 0) r = p_avcodec_send_frame(c, s); if (r >= 0) p_avcodec_send_frame(c, NULL);
        while (r >= 0 && p_avcodec_receive_packet(c, k) >= 0) { *data = realloc(*data, len + k->size); memcpy(*data + len, k->data, k->size); len += k->size; p_av_packet_unref(k); }
    }
    p_av_dict_free(&d); p_av_packet_free(&k); if (c) p_avcodec_free_context(&c); if (s) p_av_frame_free(&s); p_av_frame_free(&q); p_av_frame_free(&p);
    return r < 0 ? r : len;
}
void tk_free(void *p) { free(p); }

#ifdef _WIN32
// ---------- .NET ----------
// output.dll의 Bridge.Start(string)을 부른다. 그쪽이 함수들의 주소를 table에 적어 준다
typedef struct Obj { void **v; } Obj;
typedef HRESULT(STDAPICALLTYPE *Create)(REFCLSID, REFIID, void **);
int tk_net(const wchar_t *dll, void **table) {
    static const GUID META = { 0x9280188d, 0xe8e, 0x4867, { 0xb3, 0xc, 0x7f, 0xa8, 0x38, 0x84, 0xe8, 0xde } }, IMETA = { 0xD332DB9E, 0xB9B3, 0x4125, { 0x82, 0x07, 0xA1, 0x48, 0x84, 0xF5, 0x32, 0x16 } },
        IINFO = { 0xBD39D1D2, 0xBA2F, 0x486a, { 0x89, 0xB0, 0xB4, 0xB0, 0xCB, 0x46, 0x68, 0x91 } }, HOST = { 0x90F1A06E, 0x7712, 0x4762, { 0x86, 0xB5, 0x7A, 0x5E, 0xBA, 0x6B, 0xDB, 0x02 } },
        IHOST = { 0x90F1A06C, 0x7712, 0x4762, { 0x86, 0xB5, 0x7A, 0x5E, 0xBA, 0x6B, 0xDB, 0x02 } };
    HMODULE m = LoadLibraryExW(L"mscoree.dll", NULL, LOAD_LIBRARY_SEARCH_SYSTEM32); Create f = m ? (Create)GetProcAddress(m, "CLRCreateInstance") : NULL; if (!f) return -1;
    Obj *meta = NULL, *info = NULL, *host = NULL; HRESULT r = f(&META, &IMETA, (void **)&meta); if (r < 0) return r;
    r = ((HRESULT(STDMETHODCALLTYPE *)(Obj *, const wchar_t *, REFIID, void **))meta->v[3])(meta, L"v4.0.30319", &IINFO, (void **)&info); if (r < 0) return r;
    r = ((HRESULT(STDMETHODCALLTYPE *)(Obj *, REFCLSID, REFIID, void **))info->v[9])(info, &HOST, &IHOST, (void **)&host); if (r < 0) return r;
    r = ((HRESULT(STDMETHODCALLTYPE *)(Obj *))host->v[3])(host); if (r < 0) return r;
    wchar_t arg[32]; DWORD ret = 1; _snwprintf(arg, 32, L"%llu", (unsigned long long)table);
    r = ((HRESULT(STDMETHODCALLTYPE *)(Obj *, const wchar_t *, const wchar_t *, const wchar_t *, const wchar_t *, DWORD *))host->v[11])(host, dll, L"TonekoNative.Bridge", L"Start", arg, &ret);
    return r < 0 ? r : (int)ret;
}
#endif
