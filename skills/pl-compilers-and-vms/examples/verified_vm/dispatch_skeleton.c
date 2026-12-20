/* Minimal original sketch: defense-in-depth bytecode VM helpers with
 * power-of-two register-bank masking, memcpy-based quiet-NaN canonicalization,
 * 256-entry padded computed-goto dispatch, and portable switch fallback. */

#include <stdint.h>
#include <string.h>

#define REG_BANK_MASK 0x7Fu
#define CANONICAL_QNAN 0x7FF8000000000000ULL

static inline int32_t read_i32_slot(const int32_t regs[128], uint8_t raw_idx) {
    return regs[raw_idx & REG_BANK_MASK];
}

static inline uint64_t canonicalize_double(double d) {
    uint64_t bits = 0;
    memcpy(&bits, &d, sizeof(bits));
    if (d != d) {
        return CANONICAL_QNAN;
    }
    return bits;
}

enum VmStatus {
    VM_OK = 0,
    VM_ERR_INVALID_OPCODE = 1
};

enum OpCode {
    OP_NOP = 0,
    OP_ADD_I32 = 1,
    OP_HALT = 2
};

enum VmStatus exec_verified(const uint8_t *code, size_t len, int32_t regs[128]) {
    size_t ip = 0;
    if (len == 0) {
        return VM_ERR_INVALID_OPCODE;
    }

#if defined(__GNUC__) || defined(__clang__)
    static const void *const table[256] = {
        [0 ... 255] = &&op_invalid,
        [OP_NOP] = &&op_nop,
        [OP_ADD_I32] = &&op_add_i32,
        [OP_HALT] = &&op_halt
    };
#define DISPATCH()                                                             \
    do {                                                                       \
        if (ip >= len) return VM_ERR_INVALID_OPCODE;                           \
        goto *table[code[ip++]];                                               \
    } while (0)

    DISPATCH();
op_nop:
    DISPATCH();
op_add_i32:
    if (ip + 3 > len) return VM_ERR_INVALID_OPCODE;
    {
        uint8_t dst = code[ip++] & REG_BANK_MASK;
        int32_t lhs = read_i32_slot(regs, code[ip++]);
        int32_t rhs = read_i32_slot(regs, code[ip++]);
        regs[dst] = (int32_t)((uint32_t)lhs + (uint32_t)rhs);
    }
    DISPATCH();
op_halt:
    return VM_OK;
op_invalid:
    return VM_ERR_INVALID_OPCODE;
#undef DISPATCH
#else
    while (ip < len) {
        uint8_t op = code[ip++];
        switch (op) {
            case OP_NOP:
                break;
            case OP_ADD_I32:
                if (ip + 3 > len) return VM_ERR_INVALID_OPCODE;
                {
                    uint8_t dst = code[ip++] & REG_BANK_MASK;
                    int32_t lhs = read_i32_slot(regs, code[ip++]);
                    int32_t rhs = read_i32_slot(regs, code[ip++]);
                    regs[dst] = (int32_t)((uint32_t)lhs + (uint32_t)rhs);
                }
                break;
            case OP_HALT:
                return VM_OK;
            default:
                return VM_ERR_INVALID_OPCODE;
        }
    }
    return VM_ERR_INVALID_OPCODE;
#endif
}
