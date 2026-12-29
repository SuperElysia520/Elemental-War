package cn.sky.hadoop;

import org.apache.hadoop.io.LongWritable;
import org.apache.hadoop.io.Text;
import org.apache.hadoop.mapreduce.Mapper;

import java.io.IOException;

/**
 * Input : one NOAA ISD-Lite hourly record.
 * Output: key = "month/day" (for example 01/05), value = observed temperature
 *         in tenths of a degree Celsius.
 */
public class TemperatureMapper
        extends Mapper<LongWritable, Text, Text, LongWritable> {

    private static final long MISSING = -9999L;

    @Override
    protected void map(
            LongWritable key,
            Text value,
            Context context) throws IOException, InterruptedException {

        String line = value.toString().trim();
        if (line.isEmpty()) {
            return;
        }

        String[] fields = line.split("\\s+");
        if (fields.length < 5) {
            return;
        }

        try {
            String month = fields[1];
            String day = fields[2];
            int monthValue = Integer.parseInt(month);
            int dayValue = Integer.parseInt(day);
            long temperature = Long.parseLong(fields[4]);

            // Only structurally valid dates and non-missing observations take part.
            if (monthValue < 1 || monthValue > 12 || dayValue < 1 || dayValue > 31) {
                return;
            }
            if (temperature != MISSING) {
                context.write(
                    new Text(month + "/" + day),
                    new LongWritable(temperature)
                );
            }
        } catch (NumberFormatException ignored) {
            // Malformed records do not participate in the aggregation.
        }
    }
}
