using Electronic.Contract.Chips;

namespace Core.Parts.W65C02S;

/// <summary>
/// The W65C02S microprocessor, a chip of <c>core</c> that talks only through its pins.
/// </summary>
/// <remarks>
/// <para>
/// A state machine advanced once per bus cycle: each instruction is a sequence of micro-steps, and an index moves to the
/// next one on each falling edge of PHI2. Nothing on this path allocates or yields.
/// </para>
/// <para>
/// Bus timing: a bus cycle runs from one falling edge of PHI2 to the next. After the falling edge the CPU puts the address,
/// RWB, SYNC, VPB and MLB of the new cycle (tADS); after PHI2 rises it drives the data bus if the cycle writes (tMDS), and
/// holds it a little after the next fall (tDHW); on that fall it latches the data bus if the cycle reads. RESB, RDY, IRQB,
/// NMIB and SOB are sampled on the falling edge: RESB low holds the CPU at the start of its seven-cycle reset sequence,
/// RDY low repeats the cycle, a falling edge on NMIB or SOB is caught there. BE low floats the address bus, the data bus
/// and RWB. The delays are those of the datasheet at 5 V. At power-on its registers come from the seed.
/// </para>
/// <para>Brought over from W65C02S.cs in V1 (6502-builder, c25b817).</para>
/// </remarks>
public sealed class W65C02SChip : IChip
{
    private const int StackPage = 0x100;
    private const int NmiVector = 0xFFFA, ResetVector = 0xFFFC, IrqVector = 0xFFFE;

    // Delays, in nanoseconds, at 5 V.
    private const int AddressDelay = 30; // tADS: address, RWB, SYNC, VPB and MLB after PHI2 falls.
    private const int WriteDataDelay = 25; // tMDS: write data after PHI2 rises.
    private const int DataHold = 10; // tDHW: write data held after PHI2 falls.
    private const int BusEnableDelay = 30; // tBVD: the buses after BE moves.
    private const int ClockOutputDelay = 5; // PHI1O and PHI2O after PHI2.

    // The pins of the group of control outputs, by bit: RWB is the one BE releases.
    private const int Rwb = 1, Sync = 2, Vpb = 4, Mlb = 8;

    // The pins of the group of inputs sampled on the falling edge, by bit.
    private const int Resb = 1, Rdy = 2, Irqb = 4, Nmib = 8, Sob = 16;

    private const int Floating = -1;

    private readonly Operation[] _operations = new Operation[256];
    private readonly AddressingMode[] _modes = new AddressingMode[256];

    private PinGroup _addressBus, _dataBus, _controls, _inputs, _phi2, _be, _clockOutputs;

    // Registers.
    private int _pc, _s, _a, _x, _y;
    private bool _n, _v, _b, _d, _i, _z, _c;

    // The bus cycle under way.
    private int _address, _dataOut;
    private bool _write, _sync, _vector, _lock;

    // Where the CPU is in its sequence of bus cycles.
    private Sequence _sequence;
    private int _step;
    private int _opcode;
    private Operation _operation;
    private AddressingMode _mode;
    private int _pointer, _low, _effective, _value;
    private bool _decimalExtra;

    /// <summary>The byte the last bus cycle left on the data bus.</summary>
    private int _lastBusByte;

    // What was last written to each group of outputs, so that a group is only written when it changes.
    private int _shownAddress, _shownData, _shownControls, _shownClocks;

    // Pins and halts.
    private bool _clockHigh, _resetHeld, _nmiHigh, _soHigh, _irqLow, _nmiPending;
    private bool _stopped, _waiting;

    public W65C02SChip()
    {
        var table = W65C02SOpcodes.Table;
        for (var code = 0; code < 256; code++)
        {
            var opcode = table[code];
            _operations[code] = Decode(opcode.Mnemonic);
            _modes[code] = opcode.Mode;
        }
    }

    /// <summary>The registers as they stand: between two instructions, as they were left by the last one.</summary>
    public W65C02SRegisters Registers => new((ushort)_pc, (byte)_s, (byte)_a, (byte)_x, (byte)_y, (byte)Status());

    /// <summary>
    /// Loads the registers and starts over with an opcode fetch at <see cref="W65C02SRegisters.PC"/>: the fetch is the bus
    /// cycle under way, shown on the pins from the CPU's next wake. For tests and tools, on a powered CPU.
    /// </summary>
    public void Load(W65C02SRegisters registers)
    {
        _pc = registers.PC;
        _s = registers.S;
        _a = registers.A;
        _x = registers.X;
        _y = registers.Y;
        SetStatus(registers.P);
        _stopped = false;
        _waiting = false;
        _nmiPending = false;
        _resetHeld = false;
        BeginInstruction();
    }

    public void Declare(IPinDeclarations pins)
    {
        // By the pinout of the 40-pin DIP, least significant first: A0 to A15, then D0 to D7.
        _addressBus = pins.Group([9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 22, 23, 24, 25]);
        _dataBus = pins.Group([33, 32, 31, 30, 29, 28, 27, 26]);
        _controls = pins.Group([34, 7, 1, 5]); // RWB, SYNC, VPB, MLB
        _inputs = pins.Group([40, 2, 4, 6, 38]); // RESB, RDY, IRQB, NMIB, SOB
        _phi2 = pins.Group([37], WakeOn.Edge);
        _be = pins.Group([36], WakeOn.Change);
        _clockOutputs = pins.Group([3, 39]); // PHI1O, PHI2O
    }

    public void PowerOn(in Pins pins)
    {
        _shownAddress = Floating;
        _shownData = Floating;
        _shownControls = Floating;
        _shownClocks = Floating;
        var random = pins.Random;
        _pc = random.NextInt32(0x10000);
        _s = random.NextInt32(0x100);
        _a = random.NextInt32(0x100);
        _x = random.NextInt32(0x100);
        _y = random.NextInt32(0x100);
        _n = random.NextBoolean();
        _v = random.NextBoolean();
        _d = random.NextBoolean();
        _i = random.NextBoolean();
        _z = random.NextBoolean();
        _c = random.NextBoolean();
        _b = false;
        _lastBusByte = 0;
        _stopped = false;
        _waiting = false;
        _resetHeld = false;
        _irqLow = false;
        _nmiPending = false;
        _clockHigh = pins.IsHigh(_phi2);
        var inputs = pins.Read(_inputs);
        _nmiHigh = (inputs & Nmib) != 0;
        _soHigh = (inputs & Sob) != 0;
        BeginInstruction();
    }

    public void Wake(in Pins pins)
    {
        var fell = pins.Fell(_phi2);
        var rose = !fell && pins.Rose(_phi2);
        if (fell)
        {
            _clockHigh = false;
            EndCycle(in pins);
        }
        else if (rose)
        {
            _clockHigh = true;
        }

        DriveOutputs(in pins, fell, rose);
    }

    /// <summary>The falling edge of PHI2: the bus cycle under way ends, and the next one starts.</summary>
    private void EndCycle(in Pins pins)
    {
        var inputs = pins.Read(_inputs);
        if ((inputs & Resb) == 0)
        {
            _resetHeld = true;
            StartReset();
            return;
        }

        _resetHeld = false;

        var nmiHigh = (inputs & Nmib) != 0;
        if (_nmiHigh && !nmiHigh)
            _nmiPending = true;
        _nmiHigh = nmiHigh;

        var soHigh = (inputs & Sob) != 0;
        if (_soHigh && !soHigh)
            _v = true;
        _soHigh = soHigh;

        _irqLow = (inputs & Irqb) == 0;

        if ((inputs & Rdy) == 0)
            return;

        _lastBusByte = _write ? _dataOut : pins.Read(_dataBus);
        Advance(_lastBusByte);
    }

    /// <summary>Drives the outputs as the state says they should be, writing only the groups that changed.</summary>
    private void DriveOutputs(in Pins pins, bool fell, bool rose)
    {
        var busEnabled = pins.IsHigh(_be);
        var writing = _write && !_resetHeld;
        // With no edge of PHI2, only BE has moved, or the power has just come on.
        var edge = fell || rose;

        var address = busEnabled ? _address : Floating;
        if (address != _shownAddress)
        {
            _shownAddress = address;
            var after = edge ? AddressDelay : BusEnableDelay;
            if (address == Floating)
                pins.Release(_addressBus, after);
            else
                pins.Write(_addressBus, address, after);
        }

        var driven = busEnabled ? Rwb | Sync | Vpb | Mlb : Sync | Vpb | Mlb;
        var controls = driven
            & ((writing ? 0 : Rwb) | (_sync && !_resetHeld ? Sync : 0) | (_vector ? 0 : Vpb) | (_lock ? 0 : Mlb));
        var shownControls = controls | (driven << 4);
        if (shownControls != _shownControls)
        {
            _shownControls = shownControls;
            pins.WriteOnly(_controls, controls, driven, edge ? AddressDelay : BusEnableDelay);
        }

        var data = busEnabled && writing && _clockHigh ? _dataOut : Floating;
        if (data != _shownData)
        {
            _shownData = data;
            if (data == Floating)
                pins.Release(_dataBus, fell ? DataHold : BusEnableDelay);
            else
                pins.Write(_dataBus, data, rose ? WriteDataDelay : BusEnableDelay);
        }

        var clocks = _clockHigh ? 0b10 : 0b01;
        if (clocks != _shownClocks)
        {
            _shownClocks = clocks;
            pins.Write(_clockOutputs, clocks, ClockOutputDelay);
        }
    }

    // Bus cycles. Each micro-step puts exactly one, or ends the instruction.

    private void Read(int address)
    {
        _address = address & 0xFFFF;
        _write = false;
        _sync = false;
        _vector = false;
        _lock = false;
    }

    private void ReadOperand()
    {
        Read(_pc);
        _pc = (_pc + 1) & 0xFFFF;
    }

    private void ReadVector(int address)
    {
        Read(address);
        _vector = true;
    }

    private void ReadLocked(int address)
    {
        Read(address);
        _lock = true;
    }

    private void Write(int address, int value)
    {
        _address = address & 0xFFFF;
        _dataOut = value & 0xFF;
        _write = true;
        _sync = false;
        _vector = false;
        _lock = false;
    }

    private void Push(int value)
    {
        Write(StackPage | _s, value);
        _s = (_s - 1) & 0xFF;
    }

    private void Pull()
    {
        _s = (_s + 1) & 0xFF;
        Read(StackPage | _s);
    }

    // Sequencing.

    /// <summary>The bus cycle under way has ended with this byte on the data bus: run the next micro-step.</summary>
    private void Advance(int data)
    {
        switch (_sequence)
        {
            case Sequence.Halted:
                BeginInstruction();
                break;
            case Sequence.OpcodeFetch:
                _pc = (_pc + 1) & 0xFFFF;
                _opcode = data;
                _operation = _operations[data];
                _mode = _modes[data];
                _decimalExtra = _d && _operation is Operation.Adc or Operation.Sbc;
                _sequence = Sequence.Execute;
                _step = 0;
                Execute(0);
                break;
            case Sequence.Execute:
                Execute(data);
                break;
            case Sequence.Access:
                Access(data);
                break;
            case Sequence.Interrupt:
                InterruptStep(data);
                break;
            case Sequence.Reset:
                ResetStep(data);
                break;
        }
    }

    /// <summary>Between two instructions: a halt, an interrupt, or the next opcode fetch.</summary>
    private void BeginInstruction()
    {
        if (_stopped)
        {
            Read(_pc);
            _sequence = Sequence.Halted;
            return;
        }

        if (_waiting)
        {
            if (_irqLow || _nmiPending)
            {
                _waiting = false;
            }
            else
            {
                Read(_pc);
                _sequence = Sequence.Halted;
                return;
            }
        }

        if (_nmiPending)
        {
            _nmiPending = false;
            StartInterrupt(NmiVector);
            return;
        }

        if (_irqLow && !_i)
        {
            StartInterrupt(IrqVector);
            return;
        }

        Read(_pc);
        _sync = true;
        _sequence = Sequence.OpcodeFetch;
    }

    /// <summary>
    /// The seven-cycle reset sequence, shaped like BRK: two cycles at the program counter, three stack
    /// reads (the W65C02S does not write them), then the vector at $FFFC/$FFFD.
    /// </summary>
    private void StartReset()
    {
        _stopped = false;
        _waiting = false;
        _nmiPending = false;
        _sequence = Sequence.Reset;
        _step = 0;
        ResetStep(0);
    }

    private void ResetStep(int data)
    {
        switch (_step++)
        {
            case 0: Read(_pc); break;
            case 1: Read(_pc); break;
            case 2: Read(StackPage | _s); break;
            case 3: Read(StackPage | ((_s - 1) & 0xFF)); break;
            case 4: Read(StackPage | ((_s - 2) & 0xFF)); break;
            case 5:
                _s = (_s - 3) & 0xFF;
                ReadVector(ResetVector);
                break;
            case 6:
                _low = data;
                ReadVector(ResetVector + 1);
                break;
            default:
                _pc = (data << 8) | _low;
                _i = true;
                _d = false;
                BeginInstruction();
                break;
        }
    }

    private void StartInterrupt(int vector)
    {
        _sequence = Sequence.Interrupt;
        _effective = vector;
        _step = 0;
        InterruptStep(0);
    }

    private void InterruptStep(int data)
    {
        switch (_step++)
        {
            case 0: Read(_pc); break;
            case 1: Read(_pc); break;
            case 2: Push(_pc >> 8); break;
            case 3: Push(_pc); break;
            case 4: Push(Status() & ~0x10); break;
            case 5:
                _i = true;
                _d = false;
                ReadVector(_effective);
                break;
            case 6:
                _low = data;
                ReadVector(_effective + 1);
                break;
            default:
                _pc = (data << 8) | _low;
                BeginInstruction();
                break;
        }
    }

    /// <summary>The micro-steps of the instruction after its opcode fetch.</summary>
    private void Execute(int data)
    {
        var step = _step++;
        switch (_operation)
        {
            case Operation.Undefined: Undefined(step, data); return;
            case Operation.Brk: Brk(step, data); return;
            case Operation.Jsr: Jsr(step, data); return;
            case Operation.Rts: Rts(step, data); return;
            case Operation.Rti: Rti(step, data); return;
            case Operation.Jmp: Jmp(step, data); return;
            case Operation.Pha:
            case Operation.Php:
            case Operation.Phx:
            case Operation.Phy:
                PushRegister(step);
                return;
            case Operation.Pla:
            case Operation.Plp:
            case Operation.Plx:
            case Operation.Ply:
                PullRegister(step, data);
                return;
            case Operation.Wai:
            case Operation.Stp:
                WaitOrStop(step);
                return;
        }

        switch (_mode)
        {
            case AddressingMode.Relative: Branch(step, data); return;
            case AddressingMode.ZeroPageRelative: BranchOnBit(step, data); return;
            case AddressingMode.Implied:
            case AddressingMode.Accumulator:
                Implied(step);
                return;
            case AddressingMode.Immediate: Immediate(step, data); return;
            default: Addressing(step, data); return;
        }
    }

    /// <summary>The W65C02S runs undefined opcodes as no-operations of different lengths and timings.</summary>
    private void Undefined(int step, int data)
    {
        switch (_mode)
        {
            case AddressingMode.Immediate:
                if (step == 0) ReadOperand(); else BeginInstruction();
                break;
            case AddressingMode.ZeroPage:
                if (step == 0) ReadOperand();
                else if (step == 1) Read(data);
                else BeginInstruction();
                break;
            case AddressingMode.ZeroPageX:
                if (step == 0) ReadOperand();
                else if (step == 1) { _pointer = data; Read(data); }
                else if (step == 2) Read((_pointer + _x) & 0xFF);
                else BeginInstruction();
                break;
            case AddressingMode.Absolute:
                if (step <= 1) ReadOperand();
                else if (step == 2) Read(_pc - 1);
                else BeginInstruction();
                break;
            default:
                BeginInstruction(); // one byte, one cycle
                break;
        }
    }

    private void Brk(int step, int data)
    {
        switch (step)
        {
            case 0: ReadOperand(); break;
            case 1: Push(_pc >> 8); break;
            case 2: Push(_pc); break;
            case 3: Push(Status() | 0x10); break;
            case 4:
                _i = true;
                _d = false;
                ReadVector(IrqVector);
                break;
            case 5:
                _low = data;
                ReadVector(IrqVector + 1);
                break;
            default:
                _pc = (data << 8) | _low;
                BeginInstruction();
                break;
        }
    }

    private void Jsr(int step, int data)
    {
        switch (step)
        {
            case 0: ReadOperand(); break;
            case 1:
                _low = data;
                Read(StackPage | _s);
                break;
            case 2: Push(_pc >> 8); break;
            case 3: Push(_pc); break;
            case 4: Read(_pc); break;
            default:
                _pc = (data << 8) | _low;
                BeginInstruction();
                break;
        }
    }

    private void Rts(int step, int data)
    {
        switch (step)
        {
            case 0: Read(_pc); break;
            case 1: Read(StackPage | _s); break;
            case 2: Pull(); break;
            case 3:
                _low = data;
                Pull();
                break;
            case 4:
                _pc = (data << 8) | _low;
                ReadOperand();
                break;
            default:
                BeginInstruction();
                break;
        }
    }

    private void Rti(int step, int data)
    {
        switch (step)
        {
            case 0: Read(_pc); break;
            case 1: Read(StackPage | _s); break;
            case 2: Pull(); break;
            case 3:
                SetStatus(data);
                _b = false;
                Pull();
                break;
            case 4:
                _low = data;
                Pull();
                break;
            default:
                _pc = (data << 8) | _low;
                BeginInstruction();
                break;
        }
    }

    private void Jmp(int step, int data)
    {
        switch (step)
        {
            case 0:
                ReadOperand();
                return;
            case 1:
                _low = data;
                if (_mode == AddressingMode.Absolute) Read(_pc); else ReadOperand();
                return;
            case 2:
                if (_mode == AddressingMode.Absolute)
                {
                    _pc = (data << 8) | _low;
                    BeginInstruction();
                    return;
                }
                _pointer = (data << 8) | _low;
                if (_mode == AddressingMode.AbsoluteIndirect)
                {
                    Read(_pointer);
                }
                else
                {
                    Read(_pc - 2);
                    _pointer = (_pointer + _x) & 0xFFFF;
                }
                return;
        }

        if (_mode == AddressingMode.AbsoluteIndirect)
        {
            // The 65C02 fixes the NMOS page-wrap bug with an extra cycle: it first reads the wrapped
            // address, then the right one.
            switch (step)
            {
                case 3:
                    _low = data;
                    Read((_pointer & 0xFF00) | ((_pointer + 1) & 0xFF));
                    return;
                case 4:
                    Read(_pointer + 1);
                    return;
            }
        }
        else
        {
            switch (step)
            {
                case 3:
                    Read(_pointer);
                    return;
                case 4:
                    _low = data;
                    Read(_pointer + 1);
                    return;
            }
        }

        _pc = (data << 8) | _low;
        BeginInstruction();
    }

    private void PushRegister(int step)
    {
        switch (step)
        {
            case 0: Read(_pc); break;
            case 1:
                Push(_operation switch
                {
                    Operation.Pha => _a,
                    Operation.Php => Status() | 0x10,
                    Operation.Phx => _x,
                    _ => _y,
                });
                break;
            default:
                BeginInstruction();
                break;
        }
    }

    private void PullRegister(int step, int data)
    {
        switch (step)
        {
            case 0: Read(_pc); break;
            case 1: Read(StackPage | _s); break;
            case 2: Pull(); break;
            default:
                switch (_operation)
                {
                    case Operation.Plp:
                        SetStatus(data);
                        _b = false;
                        break;
                    case Operation.Pla: _a = NZ(data); break;
                    case Operation.Plx: _x = NZ(data); break;
                    default: _y = NZ(data); break;
                }
                BeginInstruction();
                break;
        }
    }

    private void WaitOrStop(int step)
    {
        switch (step)
        {
            case 0:
            case 1:
                Read(_pc);
                break;
            default:
                if (_operation == Operation.Wai) _waiting = true; else _stopped = true;
                BeginInstruction();
                break;
        }
    }

    private void Branch(int step, int data)
    {
        switch (step)
        {
            case 0:
                ReadOperand();
                break;
            case 1:
                if (!BranchTaken())
                {
                    BeginInstruction();
                    break;
                }
                _effective = (_pc + (sbyte)data) & 0xFFFF;
                Read(_pc);
                break;
            case 2:
                if (((_effective ^ _pc) & 0xFF00) != 0)
                {
                    Read((_pc & 0xFF00) | (_effective & 0xFF));
                    break;
                }
                _pc = _effective;
                BeginInstruction();
                break;
            default:
                _pc = _effective;
                BeginInstruction();
                break;
        }
    }

    private bool BranchTaken() => _operation switch
    {
        Operation.Bpl => !_n,
        Operation.Bmi => _n,
        Operation.Bvc => !_v,
        Operation.Bvs => _v,
        Operation.Bcc => !_c,
        Operation.Bcs => _c,
        Operation.Bne => !_z,
        Operation.Beq => _z,
        _ => true, // BRA
    };

    /// <summary>BBR and BBS: test a bit of a byte in page zero, then branch.</summary>
    private void BranchOnBit(int step, int data)
    {
        switch (step)
        {
            case 0:
                ReadOperand();
                break;
            case 1:
                _pointer = data;
                Read(_pointer);
                break;
            case 2:
                _value = data;
                Read(_pointer);
                break;
            case 3:
                ReadOperand();
                break;
            case 4:
                var bitSet = ((_value >> BitNumber) & 1) != 0;
                if (bitSet != (_operation == Operation.Bbs))
                {
                    BeginInstruction();
                    break;
                }
                _effective = (_pc + (sbyte)data) & 0xFFFF;
                Read(_pc);
                break;
            case 5:
                if (((_effective ^ _pc) & 0xFF00) != 0)
                {
                    Read(_pc);
                    break;
                }
                _pc = _effective;
                BeginInstruction();
                break;
            default:
                _pc = _effective;
                BeginInstruction();
                break;
        }
    }

    /// <summary>The bit RMB, SMB, BBR and BBS work on, from their opcode.</summary>
    private int BitNumber => (_opcode >> 4) & 7;

    private void Implied(int step)
    {
        if (step == 0)
        {
            Read(_pc);
            return;
        }

        switch (_operation)
        {
            case Operation.Clc: _c = false; break;
            case Operation.Sec: _c = true; break;
            case Operation.Cli: _i = false; break;
            case Operation.Sei: _i = true; break;
            case Operation.Clv: _v = false; break;
            case Operation.Cld: _d = false; break;
            case Operation.Sed: _d = true; break;
            case Operation.Tax: _x = NZ(_a); break;
            case Operation.Tay: _y = NZ(_a); break;
            case Operation.Txa: _a = NZ(_x); break;
            case Operation.Tya: _a = NZ(_y); break;
            case Operation.Tsx: _x = NZ(_s); break;
            case Operation.Txs: _s = _x; break;
            case Operation.Inx: _x = NZ(_x + 1); break;
            case Operation.Iny: _y = NZ(_y + 1); break;
            case Operation.Dex: _x = NZ(_x - 1); break;
            case Operation.Dey: _y = NZ(_y - 1); break;
            case Operation.Inc: _a = NZ(_a + 1); break;
            case Operation.Dec: _a = NZ(_a - 1); break;
            case Operation.Asl:
            case Operation.Lsr:
            case Operation.Rol:
            case Operation.Ror:
                _a = Shift(_a);
                break;
        }
        BeginInstruction();
    }

    private void Immediate(int step, int data)
    {
        switch (step)
        {
            case 0:
                ReadOperand();
                break;
            case 1:
                Operate(data);
                if (_decimalExtra) Read(_operation == Operation.Adc ? 0x7F : 0x00); else BeginInstruction();
                break;
            default:
                BeginInstruction();
                break;
        }
    }

    /// <summary>The micro-steps that find the effective address, before <see cref="Access"/>.</summary>
    private void Addressing(int step, int data)
    {
        switch (_mode)
        {
            case AddressingMode.ZeroPage:
                if (step == 0) ReadOperand(); else BeginAccess(data);
                return;

            case AddressingMode.ZeroPageX:
            case AddressingMode.ZeroPageY:
                if (step == 0) ReadOperand();
                else if (step == 1) { _pointer = data; Read(data); }
                else BeginAccess((_pointer + (_mode == AddressingMode.ZeroPageX ? _x : _y)) & 0xFF);
                return;

            case AddressingMode.Absolute:
                if (step == 0) ReadOperand();
                else if (step == 1) { _low = data; ReadOperand(); }
                else BeginAccess((data << 8) | _low);
                return;

            case AddressingMode.AbsoluteX:
            case AddressingMode.AbsoluteY:
                if (step == 0)
                {
                    ReadOperand();
                }
                else if (step == 1)
                {
                    _low = data;
                    ReadOperand();
                }
                else if (step == 2)
                {
                    _effective = (((data << 8) | _low) + (_mode == AddressingMode.AbsoluteX ? _x : _y)) & 0xFFFF;
                    // Stores, INC and DEC always spend the fix-up cycle; reads and shifts only when the page changes.
                    if (IsStore || _operation is Operation.Inc or Operation.Dec || _effective >> 8 != data)
                        Read(_pc - 1);
                    else
                        BeginAccess(_effective);
                }
                else
                {
                    BeginAccess(_effective);
                }
                return;

            case AddressingMode.ZeroPageXIndirect:
                if (step == 0) ReadOperand();
                else if (step == 1) { _pointer = data; Read(data); }
                else if (step == 2) Read((_pointer + _x) & 0xFF);
                else if (step == 3) { _low = data; Read((_pointer + _x + 1) & 0xFF); }
                else BeginAccess((data << 8) | _low);
                return;

            case AddressingMode.ZeroPageIndirectY:
                if (step == 0)
                {
                    ReadOperand();
                }
                else if (step == 1)
                {
                    _pointer = data;
                    Read(data);
                }
                else if (step == 2)
                {
                    _low = data;
                    Read((_pointer + 1) & 0xFF);
                }
                else if (step == 3)
                {
                    _effective = (((data << 8) | _low) + _y) & 0xFFFF;
                    if (IsStore || _effective >> 8 != data) Read(_pc - 1); else BeginAccess(_effective);
                }
                else
                {
                    BeginAccess(_effective);
                }
                return;

            default: // ZeroPageIndirect
                if (step == 0) ReadOperand();
                else if (step == 1) { _pointer = data; Read(data); }
                else if (step == 2) { _low = data; Read((_pointer + 1) & 0xFF); }
                else BeginAccess((data << 8) | _low);
                return;
        }
    }

    private bool IsStore => _operation is Operation.Sta or Operation.Stx or Operation.Sty or Operation.Stz;

    private bool IsReadModifyWrite => _operation is Operation.Asl or Operation.Lsr or Operation.Rol or Operation.Ror
        or Operation.Inc or Operation.Dec or Operation.Tsb or Operation.Trb or Operation.Rmb or Operation.Smb;

    private void BeginAccess(int address)
    {
        _effective = address & 0xFFFF;
        _sequence = Sequence.Access;
        _step = 0;
        Access(0);
    }

    /// <summary>The micro-steps at the effective address: a read, a write, or a read-modify-write.</summary>
    private void Access(int data)
    {
        var step = _step++;
        if (IsStore)
        {
            if (step == 0)
            {
                Write(_effective, _operation switch
                {
                    Operation.Sta => _a,
                    Operation.Stx => _x,
                    Operation.Sty => _y,
                    _ => 0,
                });
            }
            else
            {
                BeginInstruction();
            }
            return;
        }

        if (IsReadModifyWrite)
        {
            switch (step)
            {
                case 0: ReadLocked(_effective); break;
                case 1:
                    _value = data;
                    ReadLocked(_effective);
                    break;
                case 2:
                    Write(_effective, Modify(_value));
                    _lock = true;
                    break;
                default:
                    BeginInstruction();
                    break;
            }
            return;
        }

        switch (step)
        {
            case 0:
                Read(_effective);
                break;
            case 1:
                Operate(data);
                if (_decimalExtra) Read(_effective); else BeginInstruction();
                break;
            default:
                BeginInstruction();
                break;
        }
    }

    // The arithmetic and logic unit.

    private int NZ(int value)
    {
        value &= 0xFF;
        _z = value == 0;
        _n = (value & 0x80) != 0;
        return value;
    }

    private int Status() =>
        (_n ? 0x80 : 0) | (_v ? 0x40 : 0) | 0x20 | (_b ? 0x10 : 0) | (_d ? 0x08 : 0) | (_i ? 0x04 : 0) | (_z ? 0x02 : 0) | (_c ? 0x01 : 0);

    private void SetStatus(int value)
    {
        _n = (value & 0x80) != 0;
        _v = (value & 0x40) != 0;
        _b = (value & 0x10) != 0;
        _d = (value & 0x08) != 0;
        _i = (value & 0x04) != 0;
        _z = (value & 0x02) != 0;
        _c = (value & 0x01) != 0;
    }

    private int Shift(int value)
    {
        int result;
        switch (_operation)
        {
            case Operation.Asl:
                _c = (value & 0x80) != 0;
                result = value << 1;
                break;
            case Operation.Lsr:
                _c = (value & 0x01) != 0;
                result = value >> 1;
                break;
            case Operation.Rol:
                result = (value << 1) | (_c ? 1 : 0);
                _c = (value & 0x80) != 0;
                break;
            default: // ROR
                result = (value >> 1) | (_c ? 0x80 : 0);
                _c = (value & 0x01) != 0;
                break;
        }
        return NZ(result);
    }

    private int Modify(int value)
    {
        switch (_operation)
        {
            case Operation.Inc: return NZ(value + 1);
            case Operation.Dec: return NZ(value - 1);
            case Operation.Tsb:
                _z = (value & _a) == 0;
                return value | _a;
            case Operation.Trb:
                _z = (value & _a) == 0;
                return value & ~_a & 0xFF;
            case Operation.Rmb: return value & ~(1 << BitNumber) & 0xFF;
            case Operation.Smb: return value | (1 << BitNumber);
            default: return Shift(value);
        }
    }

    private void Operate(int value)
    {
        switch (_operation)
        {
            case Operation.Lda: _a = NZ(value); break;
            case Operation.Ldx: _x = NZ(value); break;
            case Operation.Ldy: _y = NZ(value); break;
            case Operation.And: _a = NZ(_a & value); break;
            case Operation.Ora: _a = NZ(_a | value); break;
            case Operation.Eor: _a = NZ(_a ^ value); break;
            case Operation.Adc: AddWithCarry(value); break;
            case Operation.Sbc: SubtractWithBorrow(value); break;
            case Operation.Cmp: Compare(_a, value); break;
            case Operation.Cpx: Compare(_x, value); break;
            case Operation.Cpy: Compare(_y, value); break;
            case Operation.Bit:
                _z = (_a & value) == 0;
                if (_mode != AddressingMode.Immediate) // BIT #imm only touches Z
                {
                    _n = (value & 0x80) != 0;
                    _v = (value & 0x40) != 0;
                }
                break;
        }
    }

    private void Compare(int register, int value)
    {
        _c = register >= value;
        NZ(register - value);
    }

    /// <summary>ADC, with the 65C02's decimal mode, where N and Z are valid.</summary>
    private void AddWithCarry(int value)
    {
        var a = _a;
        var carry = _c ? 1 : 0;
        if (!_d)
        {
            var sum = a + value + carry;
            _v = (~(a ^ value) & (a ^ sum) & 0x80) != 0;
            _c = sum > 0xFF;
            _a = NZ(sum);
            return;
        }

        var low = (a & 0x0F) + (value & 0x0F) + carry;
        if (low >= 0x0A)
            low = ((low + 0x06) & 0x0F) + 0x10;
        var result = (a & 0xF0) + (value & 0xF0) + low;
        var signed = (sbyte)(a & 0xF0) + (sbyte)(value & 0xF0) + low;
        _v = signed is < -128 or > 127;
        if (result >= 0xA0)
            result += 0x60;
        _c = result >= 0x100;
        _a = NZ(result);
    }

    /// <summary>SBC, with the 65C02's decimal mode, where N and Z are valid.</summary>
    private void SubtractWithBorrow(int value)
    {
        var a = _a;
        var carry = _c ? 1 : 0;
        var difference = a - value - (1 - carry);
        _v = ((a ^ value) & (a ^ difference) & 0x80) != 0;
        if (!_d)
        {
            _c = difference >= 0;
            _a = NZ(difference);
            return;
        }

        var low = (a & 0x0F) - (value & 0x0F) + carry - 1;
        var result = difference;
        if (result < 0)
            result -= 0x60;
        if (low < 0)
            result -= 0x06;
        _c = difference >= 0;
        _a = NZ(result);
    }

    private static Operation Decode(string? mnemonic) => mnemonic switch
    {
        null => Operation.Undefined,
        "ADC" => Operation.Adc, "AND" => Operation.And, "ASL" => Operation.Asl, "BCC" => Operation.Bcc,
        "BCS" => Operation.Bcs, "BEQ" => Operation.Beq, "BIT" => Operation.Bit, "BMI" => Operation.Bmi,
        "BNE" => Operation.Bne, "BPL" => Operation.Bpl, "BRA" => Operation.Bra, "BRK" => Operation.Brk,
        "BVC" => Operation.Bvc, "BVS" => Operation.Bvs, "CLC" => Operation.Clc, "CLD" => Operation.Cld,
        "CLI" => Operation.Cli, "CLV" => Operation.Clv, "CMP" => Operation.Cmp, "CPX" => Operation.Cpx,
        "CPY" => Operation.Cpy, "DEC" => Operation.Dec, "DEX" => Operation.Dex, "DEY" => Operation.Dey,
        "EOR" => Operation.Eor, "INC" => Operation.Inc, "INX" => Operation.Inx, "INY" => Operation.Iny,
        "JMP" => Operation.Jmp, "JSR" => Operation.Jsr, "LDA" => Operation.Lda, "LDX" => Operation.Ldx,
        "LDY" => Operation.Ldy, "LSR" => Operation.Lsr, "NOP" => Operation.Nop, "ORA" => Operation.Ora,
        "PHA" => Operation.Pha, "PHP" => Operation.Php, "PHX" => Operation.Phx, "PHY" => Operation.Phy,
        "PLA" => Operation.Pla, "PLP" => Operation.Plp, "PLX" => Operation.Plx, "PLY" => Operation.Ply,
        "ROL" => Operation.Rol, "ROR" => Operation.Ror, "RTI" => Operation.Rti, "RTS" => Operation.Rts,
        "SBC" => Operation.Sbc, "SEC" => Operation.Sec, "SED" => Operation.Sed, "SEI" => Operation.Sei,
        "STA" => Operation.Sta, "STP" => Operation.Stp, "STX" => Operation.Stx, "STY" => Operation.Sty,
        "STZ" => Operation.Stz, "TAX" => Operation.Tax, "TAY" => Operation.Tay, "TRB" => Operation.Trb,
        "TSB" => Operation.Tsb, "TSX" => Operation.Tsx, "TXA" => Operation.Txa, "TXS" => Operation.Txs,
        "TYA" => Operation.Tya, "WAI" => Operation.Wai,
        _ when mnemonic.StartsWith("RMB", StringComparison.Ordinal) => Operation.Rmb,
        _ when mnemonic.StartsWith("SMB", StringComparison.Ordinal) => Operation.Smb,
        _ when mnemonic.StartsWith("BBR", StringComparison.Ordinal) => Operation.Bbr,
        _ when mnemonic.StartsWith("BBS", StringComparison.Ordinal) => Operation.Bbs,
        _ => throw new ArgumentException($"The W65C02S has no instruction {mnemonic}.", nameof(mnemonic)),
    };

    private enum Sequence
    {
        Halted,
        OpcodeFetch,
        Execute,
        Access,
        Interrupt,
        Reset,
    }

    private enum Operation
    {
        Undefined,
        Adc, And, Asl, Bbr, Bbs, Bcc, Bcs, Beq, Bit, Bmi, Bne, Bpl, Bra, Brk, Bvc, Bvs,
        Clc, Cld, Cli, Clv, Cmp, Cpx, Cpy, Dec, Dex, Dey, Eor, Inc, Inx, Iny, Jmp, Jsr,
        Lda, Ldx, Ldy, Lsr, Nop, Ora, Pha, Php, Phx, Phy, Pla, Plp, Plx, Ply, Rmb, Rol,
        Ror, Rti, Rts, Sbc, Sec, Sed, Sei, Smb, Sta, Stp, Stx, Sty, Stz, Tax, Tay, Trb,
        Tsb, Tsx, Txa, Txs, Tya, Wai,
    }
}
