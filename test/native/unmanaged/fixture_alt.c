#include "fixture.h"

static int32_t alt_counter = 1000;

API int32_t CDECL fixture_add(int32_t a, int32_t b)
{
    return a + b + 1000;
}

API int32_t STDCALL fixture_add_stdcall(int32_t a, int32_t b)
{
    return a + b + 2000;
}

API int32_t STDCALL fixture_mul_stdcall(int32_t a, int32_t b)
{
    return (a * b) + 500;
}

API int32_t CDECL fixture_counter(void)
{
    return ++alt_counter;
}

/* Intentionally omits fixture_optional_tag so optional-export binding tests can verify Has<Optional> == false. */
