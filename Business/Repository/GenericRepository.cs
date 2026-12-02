using Core.Enums;
using Core.Models;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using System.Linq.Dynamic.Core;
using System.Linq.Expressions;

namespace Business.Repository
{
    public class GenericRepository<TEntity> : IGenericRepository<TEntity> where TEntity : class
    {
        private readonly IDbContextFactory<ApiDbContext> _contextFactory;
        protected IQueryable<TEntity>? _query;

        public GenericRepository(IDbContextFactory<ApiDbContext> contextFactory)
        {
            _contextFactory = contextFactory;
        }


        public GenericRepository<TEntity> Include<TProperty>(Expression<Func<TEntity, TProperty>> navigationProperty)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.Include(navigationProperty);
            return this;
        }


        public GenericRepository<TEntity> ThenInclude<TPrevious, TProperty>(Expression<Func<TPrevious, TProperty>> navigationProperty)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (_query is IIncludableQueryable<TEntity, IEnumerable<TPrevious>> collectionIncludable)
                _query = collectionIncludable.ThenInclude(navigationProperty);

            else if (_query is IIncludableQueryable<TEntity, TPrevious> referenceIncludable)
                _query = referenceIncludable.ThenInclude(navigationProperty);

            return this;
        }

        //TODO: Find a way to combine Select methods.
        public GenericRepository<User> Select<TResult>(Expression<Func<TEntity, User>> selector)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            var newQuery = _query.Select(selector);
            return new GenericRepository<User>(_contextFactory)
            {
                //_context = _context,
                _query = newQuery
            };
        }
        //public GenericRepository<ContactInformation> Select<TResult>(Expression<Func<TEntity, ContactInformation>> selector)
        //{
        //    if (_query == null)
        //        _query = _contextFactory.CreateDbContext().Set<TEntity>();

        //    var newQuery = _query.Select(selector);
        //    return new GenericRepository<ContactInformation>(_contextFactory)
        //    {
        //        //_context = _context,
        //        _query = newQuery
        //    };
        //}
        //public GenericRepository<Customer> Select<TResult>(Expression<Func<TEntity, Customer>> selector)
        //{
        //    if (_query == null)
        //        _query = _contextFactory.CreateDbContext().Set<TEntity>();

        //    var newQuery = _query.Select(selector);
        //    return new GenericRepository<Customer>(_contextFactory)
        //    {
        //        //_context = _context,
        //        _query = newQuery
        //    };
        //}


        //TODO: Find a way to combine Select Many methods.
        public GenericRepository<User> SelectMany<TResult>(Expression<Func<TEntity, IEnumerable<User>>> selector)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            var newQuery = _query.SelectMany(selector);
            return new GenericRepository<User>(_contextFactory)
            {
                //_context = _context,
                _query = newQuery
            };
        }
        //public GenericRepository<ContactInformation> SelectMany<TResult>(Expression<Func<TEntity, IEnumerable<ContactInformation>>> selector)
        //{
        //    if (_query == null)
        //        _query = _contextFactory.CreateDbContext().Set<TEntity>();

        //    var newQuery = _query.SelectMany(selector);
        //    return new GenericRepository<ContactInformation>(_contextFactory)
        //    {
        //        //_context = _context,
        //        _query = newQuery
        //    };
        //}
        //public GenericRepository<Customer> SelectMany<TResult>(Expression<Func<TEntity, IEnumerable<Customer>>> selector)
        //{
        //    if (_query == null)
        //        _query = _contextFactory.CreateDbContext().Set<TEntity>();

        //    var newQuery = _query.SelectMany(selector);
        //    return new GenericRepository<Customer>(_contextFactory)
        //    {
        //        //_context = _context,
        //        _query = newQuery
        //    };
        //}







        public GenericRepository<TEntity> OrderBy<TKey>(Expression<Func<TEntity, TKey>> keySelector)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.OrderBy(keySelector);

            return this;
        }

        public GenericRepository<TEntity> OrderByDescending<TKey>(Expression<Func<TEntity, TKey>> keySelector)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.OrderByDescending(keySelector);

            return this;
        }

        public GenericRepository<TEntity> OrderBy(string propertyName, OrderDirectionEnum orderDirection)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (orderDirection == OrderDirectionEnum.ASCENDING)
                _query = _query.OrderByColumn(propertyName);
            else
                _query = _query.OrderByColumnDescending(propertyName);

            return this;
        }

        public GenericRepository<TEntity> ThenBy(string propertyName, OrderDirectionEnum orderDirection)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (orderDirection == OrderDirectionEnum.ASCENDING)
                _query = ((IOrderedQueryable<TEntity>)_query).ThenByColumn(propertyName);
            else
                _query = ((IOrderedQueryable<TEntity>)_query).ThenByColumnDescending(propertyName);

            return this;
        }

        // For where the order before it leaves rows level. Like the named ThenBy, it needs an
        // OrderBy before it.
        public GenericRepository<TEntity> ThenBy<TKey>(Expression<Func<TEntity, TKey>> keySelector)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = ((IOrderedQueryable<TEntity>)_query).ThenBy(keySelector);

            return this;
        }

        public GenericRepository<TEntity> ThenByDescending<TKey>(Expression<Func<TEntity, TKey>> keySelector)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = ((IOrderedQueryable<TEntity>)_query).ThenByDescending(keySelector);

            return this;
        }

        public GenericRepository<TEntity> Contains(string propertyName, string value)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (string.IsNullOrEmpty(propertyName) || value == null)
                return this;

            _query = _query.Where($"{propertyName}.Contains(@0)", value);

            return this;
        }


        public GenericRepository<TEntity> FilterByColumnContains(string columnPath, string value)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.FilterByColumnContains(columnPath, value);
            return this;
        }
        public GenericRepository<TEntity> FilterByColumnEquals(string columnPath, object? value)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.FilterByColumnEquality(columnPath, value, true);
            return this;
        }

        public GenericRepository<TEntity> FilterByColumnNotEquals(string columnPath, object? value)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.FilterByColumnEquality(columnPath, value, false);
            return this;
        }

        public GenericRepository<TEntity> FilterByColumnIn(string columnPath, System.Collections.IEnumerable values)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.FilterByColumnIn(columnPath, values);
            return this;
        }
        public GenericRepository<TEntity> FilterByColumnDateBetween(string columnPath, object startValue, object endValue)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.FilterByColumnDateBetween(columnPath, startValue, endValue);
            return this;
        }

        public GenericRepository<TEntity> Where(Expression<Func<TEntity, bool>> predicate)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            _query = _query.Where(predicate);
            return this;
        }

        public GenericRepository<TEntity> AddPagging(int skip = 10, int take = 1)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (skip >= 0 && take >= 0)
                _query = _query.Skip(skip).Take(take);

            return this;
        }




        public bool Any(Expression<Func<TEntity, bool>> predicate)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            var result = _query.Any(predicate);
            Dispose();
            return result;
        }

        public async Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate)
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            var result = await _query.AnyAsync(predicate);
            Dispose();
            return result;
        }






        public int Count()
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            var result = _query.Count();
            Dispose();
            return result;
        }
        public async Task<int> CountAsync()
        {
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            var result = await _query.CountAsync();
            Dispose();
            return result;
        }





        public int Add(TEntity entity)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            context.Set<TEntity>().Add(entity);
            int result = context.SaveChanges();
            context.Dispose();
            Dispose();

            return result;
        }

        public async Task<int> AddAsync(TEntity entity)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            await context.AddAsync(entity);
            int result = await context.SaveChangesAsync();
            context.Dispose();
            Dispose();

            return result;
        }


        public int AddRange(IEnumerable<TEntity> entities)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            context.Set<TEntity>().AddRange(entities);
            int result = context.SaveChanges();
            context.Dispose();
            Dispose();

            return result;
        }

        public async Task<int> AddRangeAsync(IEnumerable<TEntity> entities)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            await context.Set<TEntity>().AddRangeAsync(entities);
            int result = await context.SaveChangesAsync();
            context.Dispose();
            Dispose();

            return result;
        }

        public int Remove(TEntity entity)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            context.Set<TEntity>().Remove(entity);
            int result = context.SaveChanges();
            context.Dispose();
            Dispose();

            return result;
        }
        public async Task<int> RemoveAsync(TEntity entity)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            context.Set<TEntity>().Remove(entity);
            int result = await context.SaveChangesAsync();
            context.Dispose();
            Dispose();

            return result;
        }

        public int RemoveRange(IEnumerable<TEntity> entities)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            context.Set<TEntity>().RemoveRange(entities);
            int result = context.SaveChanges();
            context.Dispose();
            Dispose();

            return result;
        }

        public async Task<int> RemoveRangeAsync(IEnumerable<TEntity> entities)
        {
            ApiDbContext context = _contextFactory.CreateDbContext();
            context.Set<TEntity>().RemoveRange(entities);
            int result = await context.SaveChangesAsync();
            context.Dispose();
            Dispose();

            return result;
        }


        public TEntity? Find(object? id)
        {
            TEntity? result = _contextFactory.CreateDbContext().Set<TEntity>().Find(id);

            Dispose();
            return result;
        }
        public async Task<TEntity?> FindAsync(object? id)
        {
            TEntity? result = await _contextFactory.CreateDbContext().Set<TEntity>().FindAsync(id);

            Dispose();
            return result;
        }

        public async Task<TEntity> FirstAsync(Expression<Func<TEntity, bool>> filter)
        {
            TEntity? result = null;
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            result = await _query.AsNoTracking().FirstAsync(filter);

            Dispose();
            return result;
        }


        public TEntity? FirstOrDefault(Expression<Func<TEntity, bool>>? filter = null)
        {
            TEntity? result = null;
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (filter != null)
                result = _query.AsNoTracking().FirstOrDefault(filter);
            else
                result = _query.AsNoTracking().FirstOrDefault();

            Dispose();
            return result;
        }

        public async Task<TEntity?> FirstOrDefaultAsync(Expression<Func<TEntity, bool>>? filter = null)
        {
            TEntity? result = null;
            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (filter != null)
                result = await _query.AsNoTracking().FirstOrDefaultAsync(filter);
            else
                result = await _query.AsNoTracking().FirstOrDefaultAsync();

            Dispose();
            return result;
        }

        public List<TEntity> ToList(bool isTrackingEnabled = false)
        {
            List<TEntity>? result = null;

            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (isTrackingEnabled)
                _query = _query.AsNoTracking();

            result = _query.ToList();

            Dispose();
            return result;
        }

        public async Task<List<TEntity>> ToListAsync(bool isTrackingEnabled = false)
        {
            List<TEntity>? result = null;

            if (_query == null)
                _query = _contextFactory.CreateDbContext().Set<TEntity>();

            if (!isTrackingEnabled)
                _query = _query.AsNoTracking();

            result = await _query.ToListAsync();

            Dispose();
            return result;
        }


        public void Dispose()
        {
            //_context = null;
            _query = null;
        }
    }
}
