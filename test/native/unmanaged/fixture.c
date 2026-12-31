#include "fixture.h"
#include <stddef.h>
#include <stdlib.h>
#include <string.h>

#ifdef _WIN32
#include <float.h>
#include <windows.h>
static SRWLOCK mutex = SRWLOCK_INIT;
static CONDITION_VARIABLE changed = CONDITION_VARIABLE_INIT;
#define LOCK() AcquireSRWLockExclusive(&mutex)
#define UNLOCK() ReleaseSRWLockExclusive(&mutex)
#define WAIT() SleepConditionVariableSRW(&changed, &mutex, INFINITE, 0)
#define WAKE() WakeAllConditionVariable(&changed)
#else
#include <pthread.h>
static pthread_mutex_t mutex = PTHREAD_MUTEX_INITIALIZER;
static pthread_cond_t changed = PTHREAD_COND_INITIALIZER;
#define LOCK() pthread_mutex_lock(&mutex)
#define UNLOCK() pthread_mutex_unlock(&mutex)
#define WAIT() pthread_cond_wait(&changed, &mutex)
#define WAKE() pthread_cond_broadcast(&changed)
#endif

static callback_t registered;
static int active;
static int released;
static int32_t counter;

API int32_t CDECL fixture_add(int32_t a, int32_t b) { return a + b; }
API int32_t STDCALL fixture_add_stdcall(int32_t a, int32_t b) { return a + b; }
API int32_t STDCALL fixture_mul_stdcall(int32_t a, int32_t b) { return a * b; }
API void CDECL fixture_increment(int32_t *value) { ++*value; }
API void *CDECL fixture_echo(void *value) { return value; }
API pair_t CDECL fixture_pair(pair_t value) { ++value.first; ++value.second; return value; }
API int32_t CDECL fixture_counter(void) { return ++counter; }
API int32_t CDECL fixture_optional_tag(void) { return 4242; }
API int32_t CDECL fixture_invoke(callback_t callback, int32_t value) { return callback(value); }
API int32_t CDECL fixture_invoke_stdcall(stdcall_callback_t callback, int32_t value) { return callback(value); }

typedef int32_t (CDECL *ref_callback_t)(int32_t *, int32_t *);
typedef uint8_t (CDECL *text_callback_t)(const uint16_t *);
API int32_t CDECL fixture_invoke_ref(ref_callback_t callback, int32_t value, int32_t *copy)
{
    return callback(&value, copy);
}

API uint8_t CDECL fixture_invoke_text(text_callback_t callback)
{
    const uint16_t text[] = { 65, 66, 0 };
    return callback(text);
}

/* Callers must serialize registration against unregistration. */
API void CDECL fixture_register(callback_t callback)
{
    LOCK();
    registered = callback;
    UNLOCK();
}

API int32_t CDECL fixture_registered(void)
{
    int32_t result;
    LOCK();
    result = registered != NULL;
    UNLOCK();
    return result;
}

API int32_t CDECL fixture_invoke_registered(int32_t value)
{
    callback_t callback;
    int32_t result;
    LOCK();
    callback = registered;
    if (callback == NULL) { UNLOCK(); return -1; }
    ++active;
    UNLOCK();
    result = callback(value);
    LOCK();
    --active;
    WAKE();
    UNLOCK();
    return result;
}

/* On return no in-flight callback remains. Do not call from inside a callback. */
API void CDECL fixture_unregister(void)
{
    LOCK();
    registered = NULL;
    while (active != 0) { WAIT(); }
    UNLOCK();
}

API void CDECL fixture_block(callback_t entered)
{
    entered(0);
    LOCK();
    while (!released) { WAIT(); }
    released = 0;
    UNLOCK();
}

API void CDECL fixture_release(void)
{
    LOCK();
    released = 1;
    WAKE();
    UNLOCK();
}

/* M3 ABI layout and struct roundtrip probes */
API void CDECL fixture_get_abi_layout(abi_layout_t *out_layout)
{
    if (out_layout == NULL)
    {
        return;
    }

    out_layout->pointer_size = (uint32_t)sizeof(void *);
    out_layout->size_t_size = (uint32_t)sizeof(size_t);
    out_layout->probe_size = (uint32_t)sizeof(abi_probe_t);
    out_layout->offset_tag = (uint32_t)offsetof(abi_probe_t, tag);
    out_layout->offset_count = (uint32_t)offsetof(abi_probe_t, count);
    out_layout->offset_ptr = (uint32_t)offsetof(abi_probe_t, ptr);
    out_layout->offset_length = (uint32_t)offsetof(abi_probe_t, length);
    out_layout->offset_generation = (uint32_t)offsetof(abi_probe_t, generation);
    out_layout->pair_size = (uint32_t)sizeof(pair_t);
    out_layout->pair_offset_first = (uint32_t)offsetof(pair_t, first);
    out_layout->pair_offset_second = (uint32_t)offsetof(pair_t, second);
}

API int32_t CDECL fixture_check_abi_probe(const abi_probe_t *probe, uint64_t *out_checksum)
{
    if (probe == NULL || out_checksum == NULL)
    {
        return 0;
    }

    *out_checksum = ((uint64_t)probe->tag)
        ^ (((uint64_t)(uint32_t)probe->count) << 8)
        ^ ((uint64_t)(uintptr_t)probe->ptr)
        ^ ((uint64_t)probe->length * 31ULL)
        ^ probe->generation;
    return 1;
}

/* M3 UTF-8 and NUL-terminated buffer helpers */
API int32_t CDECL fixture_utf8_strlen(const char *str)
{
    if (str == NULL)
    {
        return -1;
    }

    return (int32_t)strlen(str);
}

API uint32_t CDECL fixture_utf8_fnv1a(const uint8_t *data, size_t len)
{
    uint32_t hash = 2166136261U;
    size_t i;
    if (data == NULL && len == 0)
    {
        return 0U;
    }

    for (i = 0; i < len; ++i)
    {
        hash = (hash ^ (uint32_t)data[i]) * 16777619U;
    }

    return hash;
}

API const char *CDECL fixture_utf8_static_literal(int32_t kind, size_t *out_len)
{
    static const char empty_utf8[] = "";
    static const char ascii_utf8[] = "hello-native";
    /* "żółć 日本語 🚀" encoded explicitly as UTF-8 bytes */
    static const uint8_t multibyte_utf8[] = {
        0xC5, 0xBC, 0xC3, 0xB3, 0xC5, 0x82, 0xC4, 0x87, 0x20,
        0xE6, 0x97, 0xA5, 0xE6, 0x9C, 0xAC, 0xE8, 0xAA, 0x9E, 0x20,
        0xF0, 0x9F, 0x9A, 0x80, 0x00
    };
    static const uint8_t invalid_utf8[] = { 0xC3, 0x28, 0xFF, 0x00 };
    static const char unterminated_buf[8] = { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H' };

    if (out_len != NULL)
    {
        *out_len = 0;
    }

    switch (kind)
    {
        case 0:
            return NULL;
        case 1:
            return empty_utf8;
        case 2:
            if (out_len != NULL) { *out_len = sizeof(ascii_utf8) - 1; }
            return ascii_utf8;
        case 3:
            if (out_len != NULL) { *out_len = sizeof(multibyte_utf8) - 1; }
            return (const char *)multibyte_utf8;
        case 4:
            if (out_len != NULL) { *out_len = sizeof(invalid_utf8) - 1; }
            return (const char *)invalid_utf8;
        case 5:
            if (out_len != NULL) { *out_len = sizeof(unterminated_buf); }
            return unterminated_buf;
        default:
            return NULL;
    }
}

/* M3 allocation-accounting and dependent parent/child handle verification hooks */
typedef struct acct_parent_t
{
    uint32_t magic;
    int32_t destroyed;
    int32_t live_children;
} acct_parent_t;

typedef struct acct_child_t
{
    uint32_t magic;
    int32_t destroyed;
    acct_parent_t *parent;
} acct_child_t;

typedef struct acct_ctx_t
{
#ifdef _WIN32
    SRWLOCK lock;
#else
    pthread_mutex_t lock;
#endif
    acct_stats_t stats;
} acct_ctx_t;

#define ACCT_PARENT_MAGIC 0x5041524EU
#define ACCT_CHILD_MAGIC 0x43484C44U

static void acct_lock(acct_ctx_t *ctx)
{
#ifdef _WIN32
    AcquireSRWLockExclusive(&ctx->lock);
#else
    pthread_mutex_lock(&ctx->lock);
#endif
}

static void acct_unlock(acct_ctx_t *ctx)
{
#ifdef _WIN32
    ReleaseSRWLockExclusive(&ctx->lock);
#else
    pthread_mutex_unlock(&ctx->lock);
#endif
}

API void *CDECL fixture_acct_create(void)
{
    acct_ctx_t *ctx = (acct_ctx_t *)calloc(1, sizeof(acct_ctx_t));
    if (ctx == NULL)
    {
        return NULL;
    }

#ifdef _WIN32
    InitializeSRWLock(&ctx->lock);
#else
    pthread_mutex_init(&ctx->lock, NULL);
#endif
    return ctx;
}

API void CDECL fixture_acct_destroy(void *raw_ctx)
{
    acct_ctx_t *ctx = (acct_ctx_t *)raw_ctx;
    if (ctx == NULL)
    {
        return;
    }

#ifndef _WIN32
    pthread_mutex_destroy(&ctx->lock);
#endif
    free(ctx);
}

API void *CDECL fixture_acct_parent_create(void *raw_ctx)
{
    acct_ctx_t *ctx = (acct_ctx_t *)raw_ctx;
    acct_parent_t *parent;
    if (ctx == NULL)
    {
        return NULL;
    }

    parent = (acct_parent_t *)calloc(1, sizeof(acct_parent_t));
    if (parent == NULL)
    {
        return NULL;
    }

    parent->magic = ACCT_PARENT_MAGIC;
    acct_lock(ctx);
    ctx->stats.parent_allocs++;
    ctx->stats.live_parents++;
    acct_unlock(ctx);
    return parent;
}

API int32_t CDECL fixture_acct_parent_destroy(void *raw_ctx, void *raw_parent)
{
    acct_ctx_t *ctx = (acct_ctx_t *)raw_ctx;
    acct_parent_t *parent = (acct_parent_t *)raw_parent;
    int32_t ok = 1;
    if (ctx == NULL || parent == NULL)
    {
        return 0;
    }

    acct_lock(ctx);
    if (parent->magic != ACCT_PARENT_MAGIC || parent->destroyed != 0 || parent->live_children != 0)
    {
        ctx->stats.violations++;
        ok = 0;
    }
    else
    {
        parent->destroyed = 1;
        ctx->stats.parent_frees++;
        ctx->stats.live_parents--;
    }

    acct_unlock(ctx);
    if (ok)
    {
        parent->magic = 0;
        free(parent);
    }

    return ok;
}

API void *CDECL fixture_acct_child_create(void *raw_ctx, void *raw_parent)
{
    acct_ctx_t *ctx = (acct_ctx_t *)raw_ctx;
    acct_parent_t *parent = (acct_parent_t *)raw_parent;
    acct_child_t *child;
    if (ctx == NULL || parent == NULL)
    {
        return NULL;
    }

    acct_lock(ctx);
    if (parent->magic != ACCT_PARENT_MAGIC || parent->destroyed != 0)
    {
        ctx->stats.violations++;
        acct_unlock(ctx);
        return NULL;
    }

    child = (acct_child_t *)calloc(1, sizeof(acct_child_t));
    if (child == NULL)
    {
        acct_unlock(ctx);
        return NULL;
    }

    child->magic = ACCT_CHILD_MAGIC;
    child->parent = parent;
    parent->live_children++;
    ctx->stats.child_allocs++;
    ctx->stats.live_children++;
    acct_unlock(ctx);
    return child;
}

API int32_t CDECL fixture_acct_child_destroy(void *raw_ctx, void *raw_child)
{
    acct_ctx_t *ctx = (acct_ctx_t *)raw_ctx;
    acct_child_t *child = (acct_child_t *)raw_child;
    int32_t ok = 1;
    if (ctx == NULL || child == NULL)
    {
        return 0;
    }

    acct_lock(ctx);
    if (child->magic != ACCT_CHILD_MAGIC
        || child->destroyed != 0
        || child->parent == NULL
        || child->parent->magic != ACCT_PARENT_MAGIC
        || child->parent->destroyed != 0)
    {
        ctx->stats.violations++;
        ok = 0;
    }
    else
    {
        child->destroyed = 1;
        child->parent->live_children--;
        ctx->stats.child_frees++;
        ctx->stats.live_children--;
    }

    acct_unlock(ctx);
    if (ok)
    {
        child->magic = 0;
        free(child);
    }

    return ok;
}

API void CDECL fixture_acct_stats(void *raw_ctx, acct_stats_t *out_stats)
{
    acct_ctx_t *ctx = (acct_ctx_t *)raw_ctx;
    if (ctx == NULL || out_stats == NULL)
    {
        return;
    }

    acct_lock(ctx);
    *out_stats = ctx->stats;
    acct_unlock(ctx);
}

/* M3 callback exception-boundary, reentrancy, and gated native-thread hooks */
API int32_t CDECL fixture_invoke_token_callback(token_callback_t callback, void *token, int32_t event_code)
{
    if (callback == NULL)
    {
        return -1;
    }

    return callback(token, event_code);
}

typedef struct delayed_cb_job_t
{
    token_callback_t callback;
    void *token;
    int32_t event_code;
    int32_t result;
#ifdef _WIN32
    HANDLE gate_event;
    HANDLE thread_handle;
#else
    pthread_mutex_t lock;
    pthread_cond_t cond;
    int released;
    pthread_t thread_handle;
#endif
} delayed_cb_job_t;

#ifdef _WIN32
static DWORD WINAPI delayed_cb_thread_proc(LPVOID raw_job)
{
    delayed_cb_job_t *job = (delayed_cb_job_t *)raw_job;
    WaitForSingleObject(job->gate_event, INFINITE);
    job->result = job->callback(job->token, job->event_code);
    return 0;
}
#else
static void *delayed_cb_thread_proc(void *raw_job)
{
    delayed_cb_job_t *job = (delayed_cb_job_t *)raw_job;
    pthread_mutex_lock(&job->lock);
    while (!job->released)
    {
        pthread_cond_wait(&job->cond, &job->lock);
    }

    pthread_mutex_unlock(&job->lock);
    job->result = job->callback(job->token, job->event_code);
    return NULL;
}
#endif

API void *CDECL fixture_delayed_cb_start(token_callback_t callback, void *token, int32_t event_code)
{
    delayed_cb_job_t *job;
    if (callback == NULL)
    {
        return NULL;
    }

    job = (delayed_cb_job_t *)calloc(1, sizeof(delayed_cb_job_t));
    if (job == NULL)
    {
        return NULL;
    }

    job->callback = callback;
    job->token = token;
    job->event_code = event_code;

#ifdef _WIN32
    job->gate_event = CreateEventW(NULL, TRUE, FALSE, NULL);
    if (job->gate_event == NULL)
    {
        free(job);
        return NULL;
    }

    job->thread_handle = CreateThread(NULL, 0, delayed_cb_thread_proc, job, 0, NULL);
    if (job->thread_handle == NULL)
    {
        CloseHandle(job->gate_event);
        free(job);
        return NULL;
    }
#else
    pthread_mutex_init(&job->lock, NULL);
    pthread_cond_init(&job->cond, NULL);
    if (pthread_create(&job->thread_handle, NULL, delayed_cb_thread_proc, job) != 0)
    {
        pthread_cond_destroy(&job->cond);
        pthread_mutex_destroy(&job->lock);
        free(job);
        return NULL;
    }
#endif

    return job;
}

API void CDECL fixture_delayed_cb_release(void *raw_job)
{
    delayed_cb_job_t *job = (delayed_cb_job_t *)raw_job;
    if (job == NULL)
    {
        return;
    }

#ifdef _WIN32
    SetEvent(job->gate_event);
#else
    pthread_mutex_lock(&job->lock);
    job->released = 1;
    pthread_cond_broadcast(&job->cond);
    pthread_mutex_unlock(&job->lock);
#endif
}

API int32_t CDECL fixture_delayed_cb_join(void *raw_job, int32_t *out_result)
{
    delayed_cb_job_t *job = (delayed_cb_job_t *)raw_job;
    int32_t result;
    if (job == NULL)
    {
        return 0;
    }

#ifdef _WIN32
    WaitForSingleObject(job->thread_handle, INFINITE);
    result = job->result;
    CloseHandle(job->thread_handle);
    CloseHandle(job->gate_event);
#else
    pthread_join(job->thread_handle, NULL);
    result = job->result;
    pthread_cond_destroy(&job->cond);
    pthread_mutex_destroy(&job->lock);
#endif

    free(job);
    if (out_result != NULL)
    {
        *out_result = result;
    }

    return 1;
}

#if defined(_WIN32) && defined(_MSC_VER)
API uint32_t CDECL fixture_get_fp_control_word(void)
{
    unsigned int cw = 0;
    _controlfp_s(&cw, 0, 0);
    return (uint32_t)cw;
}

API uint32_t CDECL fixture_get_fp_status_word(void)
{
    return (uint32_t)_statusfp();
}

API void CDECL fixture_set_fp_rounding_chop(void)
{
    unsigned int cw = 0;
    _controlfp_s(&cw, _RC_CHOP, _MCW_RC);
}

API void CDECL fixture_set_fp_rounding_near(void)
{
    unsigned int cw = 0;
    _controlfp_s(&cw, _RC_NEAR, _MCW_RC);
}

API double CDECL fixture_divide_doubles(double numerator, double denominator)
{
    return numerator / denominator;
}

API void CDECL fixture_corrupt_fpu_state(void)
{
    unsigned int cw = 0;
    _clearfp();
    _controlfp_s(&cw, _RC_UP, _MCW_RC);
#if defined(_M_IX86)
    {
        unsigned int cw_x87 = 0;
        unsigned int cw_sse2 = 0;
        __control87_2(0, _EM_ZERODIVIDE | _EM_INVALID, &cw_x87, &cw_sse2);
    }
#else
    _controlfp_s(&cw, 0, _EM_ZERODIVIDE | _EM_INVALID);
#endif
}
#endif
