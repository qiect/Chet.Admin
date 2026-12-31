using Chet.Admin.Application.Mappings;
using Chet.Admin.Application.Contracts;
using Chet.Admin.Application.Runtime.Abstractions;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Modules.Organization.Contracts.Department;
using Chet.Admin.Domain.Department;
using Chet.Admin.Application.Modules.Organization.Dtos.Department;
using Chet.Admin.Application.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Runtime.Modules.Organization.Services.Department;

/// <summary>
/// 部门服务实现
/// </summary>
public class DepartmentService : IDepartmentService
{
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ILogger<DepartmentService> _logger;

    public DepartmentService(
        IDepartmentRepository departmentRepository,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ILogger<DepartmentService> logger)
    {
        _departmentRepository = departmentRepository;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _logger = logger;
    }

    /// <summary>
    /// 根据ID获取部门信息
    /// </summary>
    /// <param name="id">部门ID</param>
    /// <returns>部门数据传输对象</returns>
    public async Task<DepartmentDto> GetDepartmentByIdAsync(int id)
    {
        _logger.LogInformation("Getting department by id: {Id}", id);
        var dept = await _departmentRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(DepartmentEntity), id);
        return _mapper.Map<DepartmentDto>(dept);
    }

    /// <summary>
    /// 获取所有部门列表
    /// </summary>
    /// <returns>部门数据传输对象集合</returns>
    public async Task<IEnumerable<DepartmentDto>> GetAllDepartmentsAsync()
    {
        _logger.LogInformation("Getting all departments");
        var departments = await _departmentRepository.GetAllAsync();
        return _mapper.Map<IEnumerable<DepartmentDto>>(departments);
    }

    /// <summary>
    /// 获取部门树形结构
    /// </summary>
    /// <returns>部门树形结构集合</returns>
    public async Task<IEnumerable<DepartmentTreeDto>> GetDepartmentTreeAsync()
    {
        _logger.LogInformation("Getting department tree");
        var departments = await _departmentRepository.GetAllAsync();
        var deptDtos = _mapper.Map<List<DepartmentTreeDto>>(departments);
        return BuildDepartmentTree(deptDtos, 0);
    }

    /// <summary>
    /// 分页查询部门列表
    /// </summary>
    /// <param name="request">分页请求参数</param>
    /// <returns>分页部门列表</returns>
    public async Task<PagedResult<DepartmentDto>> GetPagedDepartmentsAsync(PagedRequest request)
    {
        _logger.LogInformation("Getting paged departments: Page {PageNumber}, Size {PageSize}", request.PageNumber, request.PageSize);
        request.Normalize();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var dbContext = _unitOfWork.DbContext;
            var keyword = request.Keyword.Trim();
            var query = dbContext.Departments.AsNoTracking()
                .Where(d => d.Code.Contains(keyword) || d.Name.Contains(keyword) || (d.Leader != null && d.Leader.Contains(keyword)));

            var totalCount = await query.CountAsync();
            var items = await query
                .Skip(request.Skip)
                .Take(request.PageSize)
                .ToListAsync();

            var deptDtos = _mapper.Map<List<DepartmentDto>>(items);
            return new PagedResult<DepartmentDto>(deptDtos, request.PageNumber, request.PageSize, totalCount);
        }

        var pagedDepts = await _departmentRepository.GetPagedAsync(request);
        var deptDtos2 = _mapper.Map<List<DepartmentDto>>(pagedDepts.Items);
        return new PagedResult<DepartmentDto>(deptDtos2, request.PageNumber, request.PageSize, pagedDepts.Metadata.TotalCount);
    }

    /// <summary>
    /// 创建部门
    /// </summary>
    /// <param name="dto">部门创建信息</param>
    /// <returns>创建后的部门数据传输对象</returns>
    public async Task<DepartmentDto> CreateDepartmentAsync(DepartmentCreateDto dto)
    {
        _logger.LogInformation("Creating department: {Code}", dto.Code);
        var existing = await _departmentRepository.GetByCodeAsync(dto.Code);
        if (existing != null)
            throw new BadRequestException($"Department code '{dto.Code}' already exists");

        if (dto.ParentId > 0 && await _departmentRepository.GetByIdAsync(dto.ParentId) == null)
        {
            throw new BadRequestException("父级部门不存在");
        }

        var dept = _mapper.Map<DepartmentEntity>(dto);
        await _departmentRepository.AddAsync(dept);
        await _departmentRepository.SaveChangesAsync();
        return _mapper.Map<DepartmentDto>(dept);
    }

    /// <summary>
    /// 更新部门信息
    /// </summary>
    /// <param name="id">部门ID</param>
    /// <param name="dto">部门更新信息</param>
    public async Task UpdateDepartmentAsync(int id, DepartmentUpdateDto dto)
    {
        _logger.LogInformation("Updating department: {Id}", id);
        var dept = await _departmentRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(DepartmentEntity), id);

        // 校验父级，避免出现自引用或环导致树形结构无限递归
        if (dto.ParentId is > 0)
        {
            var parentId = dto.ParentId.Value;
            if (parentId == id)
            {
                throw new BadRequestException("不能将部门自身设置为父级部门");
            }

            var allDepts = (await _departmentRepository.GetAllAsync()).ToList();
            if (!allDepts.Any(d => d.Id == parentId))
            {
                throw new BadRequestException("父级部门不存在");
            }

            var currentId = parentId;
            while (currentId > 0)
            {
                if (currentId == id)
                {
                    throw new BadRequestException("不能将部门移动到其子级部门下");
                }
                currentId = allDepts.FirstOrDefault(d => d.Id == currentId)?.ParentId ?? 0;
            }
        }

        _mapper.Map(dto, dept);
        _departmentRepository.Update(dept);
        await _departmentRepository.SaveChangesAsync();
    }

    /// <summary>
    /// 删除部门
    /// </summary>
    /// <param name="id">部门ID</param>
    public async Task DeleteDepartmentAsync(int id)
    {
        _logger.LogInformation("Deleting department: {Id}", id);
        var dept = await _departmentRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(DepartmentEntity), id);

        // 存在子部门时禁止删除，否则子部门会变成无法展示的孤儿节点
        var children = await _departmentRepository.GetByParentIdAsync(id);
        if (children.Any())
        {
            throw new BadRequestException("请先删除该部门下的子部门");
        }

        _departmentRepository.Delete(dept);
        await _departmentRepository.SaveChangesAsync();
    }

    /// <summary>
    /// 递归构建部门树形结构
    /// </summary>
    /// <param name="allDepts">所有部门列表</param>
    /// <param name="parentId">父节点ID</param>
    /// <returns>树形结构部门集合</returns>
    private static IEnumerable<DepartmentTreeDto> BuildDepartmentTree(List<DepartmentTreeDto> allDepts, int parentId)
    {
        return allDepts
            .Where(d => d.ParentId == parentId)
            .OrderBy(d => d.Sort)
            .Select(d =>
            {
                d.Children = BuildDepartmentTree(allDepts, d.Id).ToList();
                return d;
            })
            .ToList();
    }
}
