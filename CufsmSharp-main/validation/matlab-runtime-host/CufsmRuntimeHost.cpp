#include "mclmcrrt.h"
#include "mat.h"

#include <array>
#include <cstdio>
#include <iostream>
#include <string>

namespace {

int print_handler(const char* message)
{
    if (message != nullptr)
    {
        std::cout << "[MATLAB] " << message;
        std::cout.flush();
    }
    return 0;
}

int error_handler(const char* message)
{
    if (message != nullptr)
    {
        std::cerr << "[MATLAB ERROR] " << message;
        std::cerr.flush();
    }
    return 0;
}

void print_last_error(const char* context)
{
    const char* message = mclGetLastErrorMessage();
    std::cerr << context;
    if (message != nullptr && message[0] != '\0')
    {
        std::cerr << ": " << message;
    }
    std::cerr << '\n';
}

mxArray* require_variable(MATFile* file, const char* name)
{
    mxArray* value = matGetVariable(file, name);
    if (value == nullptr)
    {
        std::cerr << "Missing MAT variable: " << name << '\n';
    }
    return value;
}

void destroy_all(std::array<mxArray*, 11>& values)
{
    for (mxArray*& value : values)
    {
        if (value != nullptr)
        {
            mxDestroyArray(value);
            value = nullptr;
        }
    }
}

bool hide_figures(HMCRINSTANCE instance)
{
    std::array<mxArray*, 3> args{
        mxCreateDoubleScalar(0.0),
        mxCreateString("DefaultFigureVisible"),
        mxCreateString("off"),
    };
    const bool ok = mclFeval(
        instance,
        "set",
        0,
        nullptr,
        static_cast<int>(args.size()),
        args.data());
    for (mxArray* value : args)
    {
        mxDestroyArray(value);
    }
    return ok;
}

int run_main(int argc, const char** argv)
{
    if (argc != 4)
    {
        std::cerr << "Usage: " << argv[0]
                  << " <extracted-component> <input.mat> <output.mat>\n";
        mclTerminateApplication();
        return 64;
    }

    const std::string component_path = argv[1];
    const std::string input_path = argv[2];
    const std::string output_path = argv[3];

    HMCRINSTANCE instance = nullptr;
    if (!mclInitializeComponentInstanceFromExtractedLocation(
            &instance,
            error_handler,
            print_handler,
            component_path.c_str()))
    {
        print_last_error("Component initialization failed");
        mclTerminateApplication();
        return 71;
    }

    if (!hide_figures(instance))
    {
        print_last_error("Warning: could not disable figure visibility");
    }

    MATFile* input_file = matOpen(input_path.c_str(), "r");
    if (input_file == nullptr)
    {
        std::cerr << "Could not open input MAT file: " << input_path << '\n';
        mclTerminateInstance(&instance);
        mclTerminateApplication();
        return 72;
    }

    constexpr std::array<const char*, 10> names{
        "prop",
        "node",
        "elem",
        "lengths",
        "springs",
        "constraints",
        "GBTcon",
        "BC",
        "m_all",
        "neigs",
    };
    std::array<mxArray*, 11> inputs{};
    bool all_loaded = true;
    for (std::size_t index = 0; index < names.size(); ++index)
    {
        inputs[index] = require_variable(input_file, names[index]);
        all_loaded = all_loaded && inputs[index] != nullptr;
    }
    matClose(input_file);
    inputs[10] = mxCreateLogicalScalar(false);
    all_loaded = all_loaded && inputs[10] != nullptr;

    if (!all_loaded)
    {
        destroy_all(inputs);
        mclTerminateInstance(&instance);
        mclTerminateApplication();
        return 73;
    }

    std::array<mxArray*, 2> outputs{};
    std::cout << "Calling compiled stripmain...\n";
    const bool evaluated = mclFeval(
        instance,
        "stripmain",
        static_cast<int>(outputs.size()),
        outputs.data(),
        static_cast<int>(inputs.size()),
        inputs.data());

    if (!evaluated || outputs[0] == nullptr || outputs[1] == nullptr)
    {
        print_last_error("Compiled stripmain call failed");
        for (mxArray* value : outputs)
        {
            if (value != nullptr)
            {
                mxDestroyArray(value);
            }
        }
        destroy_all(inputs);
        mclTerminateInstance(&instance);
        mclTerminateApplication();
        return 74;
    }

    MATFile* output_file = matOpen(output_path.c_str(), "w");
    if (output_file == nullptr)
    {
        std::cerr << "Could not open output MAT file: " << output_path << '\n';
        for (mxArray* value : outputs)
        {
            mxDestroyArray(value);
        }
        destroy_all(inputs);
        mclTerminateInstance(&instance);
        mclTerminateApplication();
        return 75;
    }

    const bool wrote_curve = matPutVariable(output_file, "curve", outputs[0]) == 0;
    const bool wrote_shapes = matPutVariable(output_file, "shapes", outputs[1]) == 0;
    const bool closed_output = matClose(output_file) == 0;

    for (mxArray* value : outputs)
    {
        mxDestroyArray(value);
    }
    destroy_all(inputs);
    mclTerminateInstance(&instance);
    mclTerminateApplication();

    if (!wrote_curve || !wrote_shapes || !closed_output)
    {
        std::cerr << "Could not completely write output MAT file\n";
        return 76;
    }

    std::cout << "Saved: " << output_path << '\n';
    return 0;
}

}  // namespace

int main(int argc, const char** argv)
{
    const std::string log_path = argc >= 4
        ? std::string(argv[3]) + ".log"
        : "/tmp/cufsm-runtime-host.log";
    std::freopen(log_path.c_str(), "w", stdout);
    std::freopen(log_path.c_str(), "a", stderr);
    std::setvbuf(stdout, nullptr, _IONBF, 0);
    std::setvbuf(stderr, nullptr, _IONBF, 0);
    std::cerr << "Starting MATLAB Runtime host\n";

    const char* options[] = {"-noFigureWindows"};
    if (!mclInitializeApplication(options, 1))
    {
        print_last_error("mclInitializeApplication failed");
        return 70;
    }
    return mclRunMain(run_main, argc, argv);
}
