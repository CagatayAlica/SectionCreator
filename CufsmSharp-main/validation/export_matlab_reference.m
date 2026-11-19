function outputPath = export_matlab_reference()
%EXPORT_MATLAB_REFERENCE Run the historical CUFSM input with current MATLAB CUFSM.
%
% The source repositories are expected to be siblings:
%   CufsmSharp/
%   cufsm-git/
%
% Set MATLAB_CUFSM_SOURCE to override the cufsm-git location.

scriptDir = fileparts(mfilename('fullpath'));
projectDir = fileparts(scriptDir);
workspaceDir = fileparts(projectDir);

sourceDir = getenv('MATLAB_CUFSM_SOURCE');
if isempty(sourceDir)
    sourceDir = fullfile(workspaceDir, 'cufsm-git');
end

referencePath = fullfile(projectDir, 'artifacts', 'reference', 'python_reference.json');
outputDir = fullfile(projectDir, 'artifacts', 'reference');
outputPath = fullfile(outputDir, 'matlab_current_reference.json');

assert(isfolder(sourceDir), 'CUFSM source directory was not found: %s', sourceDir);
assert(isfile(referencePath), 'Python reference was not found: %s', referencePath);

addpath(sourceDir);
addpath(fullfile(sourceDir, 'analysis'));
addpath(fullfile(sourceDir, 'analysis', 'cFSM'));
addpath(fullfile(sourceDir, 'cutwp'));
addpath(fullfile(sourceDir, 'helpers'));

previousVisibility = get(groot, 'DefaultFigureVisible');
visibilityCleanup = onCleanup(@() set(groot, 'DefaultFigureVisible', previousVisibility)); %#ok<NASGU>
set(groot, 'DefaultFigureVisible', 'off');

reference = jsondecode(fileread(referencePath));
material = reference.input.material;
section = reference.input.section;

% BucklingAnalysis.py hard-codes its CUFSM material row independently of
% Material.E. Prefer the exported value and retain a compatibility fallback
% for references created before the finite_strip metadata was added.
if isfield(reference.input, 'finite_strip')
    elasticModulusKsi = reference.input.finite_strip.elastic_modulus_ksi;
    finiteStripPoisson = reference.input.finite_strip.poisson_ratio;
else
    elasticModulusKsi = 29500;
    finiteStripPoisson = 0.3;
end
shearModulusKsi = elasticModulusKsi / (2 * (1 + finiteStripPoisson));
materialNumber = 100;
prop = [materialNumber, elasticModulusKsi, elasticModulusKsi, ...
    finiteStripPoisson, finiteStripPoisson, shearModulusKsi];

caseCount = numel(reference.cases);
cases = repmat(struct( ...
    'case', '', ...
    'lengths_in', [], ...
    'lengths_mm', [], ...
    'signature', [], ...
    'all_modes', [], ...
    'stressed_nodes', []), caseCount, 1);

for caseIndex = 1:caseCount
    sourceCase = reference.cases(caseIndex);
    node = double(sourceCase.stressed_nodes);
    node(:, 1) = node(:, 1) + 1; % pyCUFSM is zero-based; MATLAB CUFSM is one-based.

    nodeCount = size(node, 1);
    elementCount = nodeCount - 1;
    thicknessIn = section.thickness_mm / 25.4;
    elem = [(1:elementCount)', (1:elementCount)', (2:nodeCount)', ...
        repmat(thicknessIn, elementCount, 1), ...
        repmat(materialNumber, elementCount, 1)];

    lengths = double(sourceCase.lengths_in(:));
    mAll = repmat({1}, numel(lengths), 1);
    springs = 0;
    constraints = 0;
    boundaryCondition = 'S-S';
    eigenvalueCount = 10;

    % No constrained-FSM modal family is selected: this is the classical
    % signature-curve calculation used by the historical Python project.
    GBTcon.ospace = 1;
    GBTcon.couple = 1;
    GBTcon.orth = 2;
    GBTcon.norm = 0;
    GBTcon.glob = 0;
    GBTcon.dist = 0;
    GBTcon.local = 0;
    GBTcon.other = 0;

    [curve, ~] = stripmain(prop, node, elem, lengths, springs, constraints, ...
        GBTcon, boundaryCondition, mAll, eigenvalueCount, false);

    allModes = zeros(numel(lengths), eigenvalueCount);
    for lengthIndex = 1:numel(lengths)
        availableModes = min(eigenvalueCount, size(curve{lengthIndex}, 1));
        allModes(lengthIndex, 1:availableModes) = ...
            curve{lengthIndex}(1:availableModes, 2)';
    end

    cases(caseIndex).case = sourceCase.case;
    cases(caseIndex).lengths_in = lengths';
    cases(caseIndex).lengths_mm = lengths' * 25.4;
    cases(caseIndex).signature = allModes(:, 1)';
    cases(caseIndex).all_modes = allModes;
    cases(caseIndex).stressed_nodes = sourceCase.stressed_nodes;
end

payload.provenance.source_repository = 'https://github.com/thinwalled/cufsm-git';
payload.provenance.source_commit = gitCommit(sourceDir);
payload.provenance.matlab_version = version;
payload.provenance.solver = 'stripmain.m';
payload.provenance.reference_repository = ...
    'https://github.com/CagatayAlica/EurocodeFunctions_V05';
payload.provenance.reference_commit = reference.provenance.source_commit;
payload.input = reference.input;
payload.cases = cases;

if ~isfolder(outputDir)
    mkdir(outputDir);
end

fileId = fopen(outputPath, 'w');
assert(fileId ~= -1, 'Could not open output file: %s', outputPath);
fileCleanup = onCleanup(@() fclose(fileId)); %#ok<NASGU>
fprintf(fileId, '%s\n', jsonencode(payload, PrettyPrint=true));

fprintf('MATLAB CUFSM reference: %s\n', outputPath);
for caseIndex = 1:caseCount
    fprintf('%s: %d lengths, first factor %.12g\n', ...
        cases(caseIndex).case, numel(cases(caseIndex).lengths_in), ...
        cases(caseIndex).signature(1));
end
end

function commit = gitCommit(sourceDir)
quotedPath = strrep(sourceDir, '"', '\"');
[status, output] = system(sprintf('git -C "%s" rev-parse HEAD', quotedPath));
if status == 0
    commit = strtrim(output);
else
    commit = 'unknown';
end
end
