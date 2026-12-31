#ifndef UNMANAGED_FIXTURE_H
#define UNMANAGED_FIXTURE_H
#include <stddef.h>
#include <stdint.h>

#ifdef _WIN32
#define API __declspec(dllexport)
#define CDECL __cdecl
#define STDCALL __stdcall
#else
#define API __attribute__((visibility("default")))
#define CDECL
#define STDCALL
#endif

typedef int32_t (CDECL *callback_t)(int32_t);
typedef int32_t (STDCALL *stdcall_callback_t)(int32_t);
typedef int32_t (CDECL *token_callback_t)(void *, int32_t);
typedef struct pair_t { int32_t first; int32_t second; } pair_t;

typedef struct abi_probe_t
{
    uint8_t tag;
    int32_t count;
    void *ptr;
    size_t length;
    uint64_t generation;
} abi_probe_t;

typedef struct abi_layout_t
{
    uint32_t pointer_size;
    uint32_t size_t_size;
    uint32_t probe_size;
    uint32_t offset_tag;
    uint32_t offset_count;
    uint32_t offset_ptr;
    uint32_t offset_length;
    uint32_t offset_generation;
    uint32_t pair_size;
    uint32_t pair_offset_first;
    uint32_t pair_offset_second;
} abi_layout_t;

typedef struct acct_stats_t
{
    int32_t parent_allocs;
    int32_t parent_frees;
    int32_t child_allocs;
    int32_t child_frees;
    int32_t live_parents;
    int32_t live_children;
    int32_t violations;
} acct_stats_t;

#endif
